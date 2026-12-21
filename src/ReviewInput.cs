using HarmonyLib;
using NobleRobot;
using Rewired;
using Rewired.Integration.UnityUI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BlippoAccess
{
    // The UI can poll before Main.OnUpdate. The TV tunes on key-up, sometimes
    // after Ctrl has already been released. Track each physical press separately.
    internal static class ReviewInput
    {
        private static bool _up, _down;

        internal static void Reset() => _up = _down = false;

        private static bool Editing()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            return selected != null && (selected.GetComponentInParent<UnityEngine.UI.InputField>() != null
                || selected.GetComponentInParent<TMPro.TMP_InputField>() != null);
        }

        private static bool Claim(KeyCode key, bool held)
        {
            if (Input.GetKeyDown(key))
                return (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && !Editing();
            return held && (Input.GetKey(key) || Input.GetKeyUp(key));
        }

        private static void Sample()
        {
            if (!Application.isFocused || GameManager.instance == null)
            {
                Reset();
                return;
            }
            _up = Claim(KeyCode.UpArrow, _up);
            _down = Claim(KeyCode.DownArrow, _down);
        }

        internal static KeyCode ReadPress()
        {
            Sample();
            if (_up && Input.GetKeyDown(KeyCode.UpArrow)) return KeyCode.UpArrow;
            if (_down && Input.GetKeyDown(KeyCode.DownArrow)) return KeyCode.DownArrow;
            return KeyCode.None;
        }

        private static bool Claimed(bool positive)
        {
            Sample();
            if (!(positive ? _up : _down)) return false;
            // Rewired has combined the input sources. Yield when a non-keyboard
            // controller is the most recently active device or the source is unknown.
            return NobleInput.player?.controllers?.GetLastActiveController()?.type == ControllerType.Keyboard;
        }

        private static bool Vertical(int action, int player) => player == 0 &&
            (action == global::Action.NAVIGATE_VERTICAL || action == global::Action.CHANNEL_NAVIGATION);

        [HarmonyPatch(typeof(RewiredStandaloneInputModule), "GetRawMoveVector")]
        public static class MenuMovePatch
        {
            public static void Postfix(ref Vector2 __result)
            {
                if (__result.y == 0f || !Claimed(__result.y > 0f)) return;
                __result.y = 0f;
            }
        }

        [HarmonyPatch(typeof(NobleInput), "GetAxis", new[] { typeof(int), typeof(int) })]
        public static class ScrollPatch
        {
            public static void Postfix(int __0, int __1, ref float __result)
            {
                if (__result == 0f || !Vertical(__0, __1) || !Claimed(__result > 0f)) return;
                __result = 0f;
            }
        }

        [HarmonyPatch(typeof(NobleInput), "GetButtonUp", new[] { typeof(int), typeof(int) })]
        public static class ReleaseUpPatch
        {
            public static void Postfix(int __0, int __1, ref bool __result)
            {
                if (!__result || !Vertical(__0, __1) || !Claimed(true)) return;
                __result = false;
            }
        }

        [HarmonyPatch(typeof(NobleInput), "GetNegativeButtonUp", new[] { typeof(int), typeof(int) })]
        public static class ReleaseDownPatch
        {
            public static void Postfix(int __0, int __1, ref bool __result)
            {
                if (!__result || !Vertical(__0, __1) || !Claimed(false)) return;
                __result = false;
            }
        }
    }
}
