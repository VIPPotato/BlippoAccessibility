using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace BlippoAccess
{
    /// <summary>
    /// Speaks whatever the on-screen pointer is resting on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// While watching a broadcast, nudging the right stick raises the game's pointer
    /// (<c>MouseCursor</c>) and reveals the virtual remote — an overlay of
    /// <c>VirtualRemoteButton</c> controls for channel up/down, captions and so on. A is
    /// the click. Sighted players see which control is under the pointer; without this
    /// handler there is nothing to hear, because those buttons are not part of the menu
    /// system the rest of the mod listens to.
    /// </para>
    /// <para>
    /// The hook is <c>VirtualRemoteButton.OnPointerEnter</c>, which the game already calls
    /// on every hover and which is where it does its own <c>button.Select()</c>. Postfixing
    /// it is read-only: the announcement is derived after the game's own handler has run.
    /// </para>
    /// <para>
    /// Naming these controls is the hard part, because the remote's buttons are icons with
    /// no label text. The name is resolved from the action the button is actually wired to:
    /// <c>VirtualRemoteButton.onClickAction</c> is a <c>UnityEvent</c> whose persistent
    /// listeners record the target object and method name set in the editor, so a button
    /// that calls <c>BroadcastDisplay.ChannelUp</c> can be named from that method rather
    /// than from a guessed object name. Text inside the control wins when it exists, and an
    /// unrecognised control falls back to a humanized object name instead of going silent.
    /// </para>
    /// </remarks>
    public static class PointerHandler
    {
        /// <summary>
        /// Suppresses a repeat announcement when the pointer jitters within one control.
        /// </summary>
        private static int _lastAnnouncedId = 0;

        /// <summary>
        /// Clears focus tracking so re-entering a control speaks again.
        /// </summary>
        public static void Reset()
        {
            _lastAnnouncedId = 0;
        }

        /// <summary>
        /// Announces a virtual remote control the pointer has moved onto.
        /// </summary>
        private static void AnnounceHover(VirtualRemoteButton remoteButton)
        {
            if (remoteButton == null || remoteButton.gameObject == null) return;

            int id = remoteButton.gameObject.GetInstanceID();
            if (id == _lastAnnouncedId) return;
            _lastAnnouncedId = id;

            string name = ResolveName(remoteButton);
            if (string.IsNullOrEmpty(name)) return;

            // Mark it as a pointer read so it is distinguishable from menu focus.
            string announcement = Loc.Get("pointer_focus", name);

            if (!IsInteractable(remoteButton))
            {
                announcement = Loc.Get("pointer_focus_unavailable", announcement);
            }

            ScreenReader.Say(announcement);
            DebugLogger.Log(LogCategory.Handler, "PointerHandler", $"Pointer: {announcement}");
        }

        /// <summary>
        /// True when the control can actually be clicked right now.
        /// </summary>
        private static bool IsInteractable(VirtualRemoteButton remoteButton)
        {
            var selectable = remoteButton.button;
            if (selectable == null) return true;

            return selectable.enabled && selectable.interactable;
        }

        /// <summary>
        /// Resolves a spoken name for a virtual remote control.
        /// </summary>
        /// <remarks>
        /// Reads the Unity-side values and hands the decision to <see cref="PointerNaming"/>,
        /// which is game-free and therefore testable with the game uninstalled. The naming
        /// rules and the asset evidence behind them live there.
        /// </remarks>
        private static string ResolveName(VirtualRemoteButton remoteButton)
        {
            var texts = new List<string>();
            var found = remoteButton.GetComponentsInChildren<TMP_Text>(true);
            if (found != null)
            {
                foreach (var text in found)
                {
                    if (text != null) texts.Add(text.text);
                }
            }

            return PointerNaming.Resolve(
                texts,
                PersistentMethods(remoteButton.onClickAction),
                PersistentMethods(remoteButton.onHoldAction),
                remoteButton.gameObject.name,
                Loc.Get);
        }

        /// <summary>
        /// Lists the method names a UnityEvent was wired to in the editor.
        /// </summary>
        /// <remarks>
        /// These are the names the designer connected, recorded in the scene's persistent call
        /// list, so they survive into the shipped build and can be read back at runtime. Blank
        /// entries are dropped: three inactive Femtofax controls carry a persistent call whose
        /// method name is empty.
        /// </remarks>
        private static List<string> PersistentMethods(UnityEvent wiredEvent)
        {
            var methods = new List<string>();
            if (wiredEvent == null) return methods;

            int count = wiredEvent.GetPersistentEventCount();
            for (int i = 0; i < count; i++)
            {
                string method = wiredEvent.GetPersistentMethodName(i);
                if (!string.IsNullOrEmpty(method)) methods.Add(method);
            }

            return methods;
        }

        [HarmonyPatch(typeof(VirtualRemoteButton), nameof(VirtualRemoteButton.OnPointerEnter))]
        public static class VirtualRemoteButtonPointerEnterPatch
        {
            /// <summary>
            /// Announces the control after the game has handled the hover.
            /// </summary>
            /// <remarks>
            /// Fire is recorded before the announcement is attempted, and deliberately before
            /// every early return in <see cref="AnnounceHover"/>. This hook has never fired in
            /// any session, so "the pointer never reached a control" and "it reached one and
            /// said nothing" are the two live hypotheses, and only a fire count separates them.
            /// </remarks>
            public static void Postfix(VirtualRemoteButton __instance)
            {
                HookLedger.MarkFired(typeof(VirtualRemoteButtonPointerEnterPatch));
                AnnounceHover(__instance);
            }
        }

        [HarmonyPatch(typeof(VirtualRemoteButton), nameof(VirtualRemoteButton.OnPointerExit))]
        public static class VirtualRemoteButtonPointerExitPatch
        {
            /// <summary>
            /// Clears focus tracking so returning to the same control speaks again.
            /// </summary>
            public static void Postfix(VirtualRemoteButton __instance)
            {
                HookLedger.MarkFired(typeof(VirtualRemoteButtonPointerExitPatch));
                if (__instance == null || __instance.gameObject == null) return;
                if (__instance.gameObject.GetInstanceID() == _lastAnnouncedId)
                {
                    _lastAnnouncedId = 0;
                }
            }
        }
    }
}
