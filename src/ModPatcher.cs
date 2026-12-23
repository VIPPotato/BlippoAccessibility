using System;
using System.Linq;
using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Applies this mod's Harmony patches independently, so a failed class does not
    /// stop the remaining classes from being attempted.
    /// </summary>
    internal static class ModPatcher
    {
        internal static void ApplyAll(HarmonyLib.Harmony harmony)
        {
            // Include nested patch classes without maintaining a separate list of handlers.
            var types = typeof(ModPatcher).Assembly.GetTypes().OrderBy(type => type.FullName, StringComparer.Ordinal);
            foreach (var type in types)
            {
                string target = null;
                string failure = null;
                try
                {
                    if (!type.IsDefined(typeof(HarmonyPatch), inherit: false)) continue;
                    target = DescribeTarget(type);
                    var patched = harmony.CreateClassProcessor(type).Patch();
                    if (patched == null || !patched.Any(method => method != null))
                        failure = "Harmony did not install a patch.";
                }
                catch (Exception ex)
                {
                    // A failed patch can still appear in Harmony's patch metadata.
                    // Record the result of the attempt instead of querying that metadata.
                    failure = ex.GetBaseException().Message;
                }
                HookLedger.RecordPatch(type, target, failure);
            }
        }

        private static string DescribeTarget(Type patchClass)
        {
            try
            {
                var patch = HarmonyMethod.Merge(HarmonyMethodExtensions.GetFromType(patchClass));
                string target = (patch.declaringType?.Name ?? "?") + "." + (patch.methodName ?? "?");
                if (patch.argumentTypes != null)
                    target += "(" + string.Join(", ", patch.argumentTypes.Select(type => type.Name)) + ")";
                return target;
            }
            catch (Exception)
            {
                // The description is only for the log; still let Harmony try to bind.
                return null;
            }
        }
    }
}
