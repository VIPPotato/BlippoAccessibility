using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;

namespace BlippoAccess
{
    /// <summary>
    /// Tracks patch installation separately from calls observed in the patch bodies.
    /// </summary>
    internal static class HookLedger
    {
        private sealed class Entry
        {
            public Type PatchClass; // Null for a reflection field check.
            public string Name;
            public string Target;
            public string Failure;
        }

        private static readonly object _gate = new();
        private static readonly List<Entry> _entries = new();
        private static readonly Dictionary<Type, long> _calls = new();

        internal static void RecordPatch(Type patchClass, string target, string failure)
        {
            string name = patchClass.DeclaringType == null
                ? patchClass.Name : patchClass.DeclaringType.Name + "." + patchClass.Name;
            lock (_gate)
                _entries.Add(new Entry { PatchClass = patchClass, Name = name, Target = target, Failure = failure });
        }

        internal static void MarkFired(Type patchClass)
        {
            lock (_gate)
            {
                _calls.TryGetValue(patchClass, out long calls);
                _calls[patchClass] = calls + 1;
            }
        }

        internal static void ResolveReflectionTargets()
        {
            CheckField(typeof(Credits), "currentSection");
            CheckField(typeof(CreditsSection), "titleText");
        }

        private static void CheckField(Type type, string field)
        {
            string failure = null;
            try
            {
                if (AccessTools.Field(type, field) == null)
                    failure = "Field not found.";
            }
            catch (Exception ex)
            {
                failure = ex.GetBaseException().Message;
            }

            lock (_gate)
                _entries.Add(new Entry { Name = type.Name + "." + field, Failure = failure });
        }

        // Use the same snapshot for the log and the spoken summary; don't call the logger
        // while holding the lock that the patch callbacks use.
        internal static int Report(string reason, out string summary)
        {
            int fired = 0, idle = 0, fields = 0;
            var failures = new List<string>();
            var lines = new List<(string Text, bool Failed)>();
            lock (_gate)
            {
                foreach (var entry in _entries)
                {
                    bool failed = entry.Failure != null;
                    string status;
                    if (failed)
                    {
                        status = entry.PatchClass == null ? "FIELD CHECK FAILED" : "PATCH FAILED";
                        failures.Add(entry.Name);
                    }
                    else if (entry.PatchClass == null)
                    {
                        status = "field resolved";
                        fields++;
                    }
                    else if (_calls.TryGetValue(entry.PatchClass, out long calls) && calls > 0)
                    {
                        status = "bound, called " + calls + "x";
                        fired++;
                    }
                    else
                    {
                        status = "bound, no recorded call";
                        idle++;
                    }

                    string line = "  [" + status + "] " + entry.Name;
                    if (entry.Target != null) line += " -> " + entry.Target;
                    if (failed) line += ": " + entry.Failure;
                    lines.Add((line, failed));
                }
            }

            MelonLogger.Msg("=== BlippoAccess hook ledger (" + reason + ") ===");
            foreach (var line in lines)
            {
                if (line.Failed) MelonLogger.Warning(line.Text);
                else MelonLogger.Msg(line.Text);
            }

            summary = Loc.Get("diag_summary", fired, idle, failures.Count);
            MelonLogger.Msg("  " + summary + " Fields resolved: " + fields + ".");
            if (failures.Count > 0) summary += " " + Loc.Get("diag_broken", string.Join(", ", failures));
            return failures.Count;
        }
    }
}
