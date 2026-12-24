using System;
using System.Collections.Generic;

namespace BlippoAccess
{
    /// <summary>
    /// Decides what to call a virtual remote control the pointer is resting on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Game-free on purpose, like <see cref="TunerGuidance"/> and <see cref="GuideAnnouncement"/>,
    /// so the naming rules are tested with the game uninstalled. <see cref="PointerHandler"/>
    /// extracts the Unity-side values and passes them in as plain strings.
    /// </para>
    /// <para>
    /// The remote's buttons are icons with no label text, so a name has to be derived. The
    /// order is: text actually inside the control, then the method the button is wired to in
    /// the editor, then the GameObject's own name. Wiring beats the object name because an
    /// earlier draft of this handler used a table of guessed object names and an asset scan
    /// disproved them.
    /// </para>
    /// <para>
    /// Measured against the shipped assets by <c>tools/pointer-asset-probe.py</c>, which reads
    /// all 23 <c>VirtualRemoteButton</c> components out of <c>level1</c> and decodes their
    /// <c>UnityEvent</c> persistent-call lists. Three findings from that read shape the rules
    /// below, and none of them were guessed:
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <b>Four buttons have no <c>onClickAction</c> at all.</b> The shuttle and scrub controls
    /// do their work through <c>onHoldAction</c> instead, so a resolver that reads only the
    /// click event finds nothing on them. Hold is therefore consulted as well.
    /// </description></item>
    /// <item><description>
    /// <b>Two buttons are named <c>&lt;&lt;</c> and <c>&gt;&gt;</c>.</b> Those names are
    /// destroyed by markup stripping, because <see cref="UiText.Clean"/> reads a '&lt;' as the
    /// start of a rich-text tag. Both therefore resolved to an empty string and were announced
    /// as nothing at all: the pointer moved onto a control and the screen stayed silent.
    /// </description></item>
    /// <item><description>
    /// <b>Four wired methods were absent from the map</b> (<c>SkipToNext</c>,
    /// <c>SkipToPrevious</c>, <c>OnVirtualScrollUp</c>, <c>OnVirtualScrollDown</c>), so they
    /// fell through to a humanized method name such as "Skip To Next".
    /// </description></item>
    /// </list>
    /// </remarks>
    public static class PointerNaming
    {
        /// <summary>
        /// Maps a wired game method name to a localization key, or null when unknown.
        /// </summary>
        /// <remarks>
        /// Every name here is a real method on the game's own types, confirmed against the
        /// decompiled source rather than inferred from an object name. The scroll and skip
        /// entries are named to match the game's own GameObject names for the same controls
        /// ("Rewind", "Fast Forward", "Chapter Next", "Chapter Prev"), so the spoken label and
        /// the authored label agree.
        /// </remarks>
        public static string KeyForMethod(string method)
        {
            switch (method)
            {
                // BroadcastDisplay / GameManager, on the virtual remote.
                case "ChannelUp": return "pointer_channel_up";
                case "ChannelDown": return "pointer_channel_down";
                case "ToggleCaptions": return "pointer_captions";
                case "ToggleInfoPanel": return "pointer_info_panel";
                case "ToggleLowDataMode": return "pointer_low_data";
                case "OpenProgramGuide": return "pointer_guide";
                case "OpenControlMenu": return "pointer_control_menu";
                case "OpenMessages": return "pointer_messages";
                case "OpenCredits": return "pointer_credits";
                case "OpenTunerCalibration": return "pointer_tuner";
                case "OpenPacketteLoad": return "pointer_packette";
                case "OpenBroadcastDisplay": return "pointer_broadcast";
                case "ReturnToPreviousScreen": return "pointer_return";

                // Credits.SkipToNext/SkipToPrevious step whole sections; the game labels the
                // controls that call them "Chapter Next" and "Chapter Prev".
                case "SkipToNext": return "pointer_next_chapter";
                case "SkipToPrevious": return "pointer_previous_chapter";

                // Credits.OnVirtualScrollUp sets userScroll = +1, and the remote button wired
                // to it is named "Rewind"; OnVirtualScrollDown sets -1 on "Fast Forward".
                case "OnVirtualScrollUp": return "pointer_rewind";
                case "OnVirtualScrollDown": return "pointer_fast_forward";

                default: return null;
            }
        }

        /// <summary>
        /// Resolves the spoken name for a control.
        /// </summary>
        /// <param name="controlTexts">Text found inside the control, in child order. May be empty.</param>
        /// <param name="clickMethods">Persistent method names on <c>onClickAction</c>.</param>
        /// <param name="holdMethods">Persistent method names on <c>onHoldAction</c>.</param>
        /// <param name="objectName">The control's GameObject name, used only as a last resort.</param>
        /// <param name="localize">Localization lookup, normally <c>Loc.Get</c>.</param>
        /// <returns>
        /// A name to speak, or null only when every source was empty. Never throws: this runs
        /// inside a Harmony postfix on every hover, where an exception would silence the screen
        /// rather than report itself.
        /// </returns>
        public static string Resolve(
            IList<string> controlTexts,
            IList<string> clickMethods,
            IList<string> holdMethods,
            string objectName,
            Func<string, string> localize)
        {
            // 1. Real text inside the control, when it has any. None of the 23 shipped remote
            //    buttons has any, but a control added by a game update might.
            if (controlTexts != null)
            {
                for (int i = 0; i < controlTexts.Count; i++)
                {
                    string content = UiText.Clean(controlTexts[i]);
                    if (!string.IsNullOrEmpty(content) && !UiText.IsDecorative(content))
                        return content;
                }
            }

            // 2. The action the button actually performs. Click first, because that is the
            //    press a player makes; hold second, because four controls have only that.
            string wired = FromMethods(clickMethods, localize)
                        ?? FromMethods(holdMethods, localize);
            if (!string.IsNullOrEmpty(wired)) return wired;

            // 3. Cleaned object name, so an unmapped control still says something.
            return Humanize(objectName);
        }

        /// <summary>
        /// Names a control from the methods one of its events is wired to.
        /// </summary>
        /// <remarks>
        /// Two passes on purpose. A mapped method anywhere in the list beats an unmapped one
        /// earlier in it, so a control wired to both a known and an unknown method is named
        /// from the known one rather than from list order.
        /// </remarks>
        private static string FromMethods(IList<string> methods, Func<string, string> localize)
        {
            if (methods == null || methods.Count == 0) return null;

            for (int i = 0; i < methods.Count; i++)
            {
                string key = KeyForMethod(methods[i]);
                if (key == null) continue;

                string phrase = localize == null ? null : localize(key);
                if (!string.IsNullOrEmpty(phrase)) return phrase;
            }

            // Wired to something unrecognised: name it from the method itself rather than
            // staying silent, so an unmapped control is still identifiable.
            for (int i = 0; i < methods.Count; i++)
            {
                string humanized = Humanize(methods[i]);
                if (!string.IsNullOrEmpty(humanized)) return humanized;
            }

            return null;
        }

        /// <summary>
        /// Turns a name like "ButtonChannelUp (Clone)" into "Channel Up".
        /// </summary>
        /// <remarks>
        /// The final <see cref="UiText.Clean"/> pass exists to collapse whitespace, but it also
        /// strips anything between '&lt;' and '&gt;' as rich-text markup. A GameObject name is
        /// not rich text, and two of the shipped controls are called "&lt;&lt;" and "&gt;&gt;",
        /// so cleaning consumed the whole name and the caller announced nothing. When cleaning
        /// empties a name that was not empty to begin with, the raw name is returned instead.
        /// That is a backstop and not the real fix: a screen reader set to low punctuation may
        /// still say nothing for "&lt;&lt;", which is why those two controls are named from
        /// their wired <c>onHoldAction</c> before it is ever reached.
        /// </remarks>
        public static string Humanize(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return null;

            string name = objectName
                .Replace("(Clone)", "")
                .Replace("_", " ")
                .Replace("-", " ")
                .Trim();

            if (name.Length == 0) return null;

            // Drop generic prefixes that carry no meaning aloud.
            foreach (string prefix in new[] { "VirtualRemote", "Virtual", "Button", "Btn" })
            {
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && name.Length > prefix.Length)
                {
                    name = name.Substring(prefix.Length).Trim();
                }
            }

            // Split camelCase into words so TTS does not run them together.
            var builder = new System.Text.StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]) && name[i - 1] != ' ')
                    builder.Append(' ');
                builder.Append(c);
            }

            string cleaned = UiText.Clean(builder.ToString());
            return string.IsNullOrEmpty(cleaned) ? name : cleaned;
        }
    }
}
