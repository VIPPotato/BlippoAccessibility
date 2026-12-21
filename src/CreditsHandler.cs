using System.Collections.Generic;
using HarmonyLib;
using NobleRobot;
using UnityEngine;

namespace BlippoAccess
{
    /// <summary>
    /// Narrates the credits roll: section titles as they scroll past, plus the individual
    /// credit lines (role and person) inside each section. F6 re-reads the current section
    /// on demand.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The game advances <c>Credits.currentSection</c> in its own <c>Update</c> by testing
    /// each section's <c>position.y</c> against a visible band, so section changes are
    /// observed by polling that field rather than by patching the scroll maths.
    /// </para>
    /// <para>
    /// Announcing a section used to speak only its title, which is what the player reported:
    /// "credits aren't being spoken, only sections of it like tv show names, video production
    /// etc, but nothing more than that like names". Each section's credit rows live in
    /// <c>Credit</c> components underneath it, exposing <c>roleTextField</c> and
    /// <c>nameTextField</c>, so the roll now reads the people too.
    /// </para>
    /// <para>
    /// The title goes into history. The credit lines follow at Low priority; F6 reads
    /// the current card or the full section as one announcement. Ctrl+Up/Down review
    /// that text without first pressing F6.
    /// </para>
    /// </remarks>
    public static class CreditsHandler
    {
        private static int _lastSection = -1;
        private static bool _leaving;
        private static ReviewSnapshot _review;
        private static readonly System.Reflection.FieldInfo CurrentSection =
            AccessTools.Field(typeof(Credits), "currentSection");

        private sealed class ReviewSnapshot
        {
            internal readonly Credits Roll;
            internal readonly int Index;
            internal readonly Transform Section;
            internal readonly string Text;

            internal ReviewSnapshot(Credits roll, int index, Transform section, string text)
            {
                Roll = roll;
                Index = index;
                Section = section;
                Text = text;
            }

            internal bool IsCurrent() => _review == this && IsActive && !SignalLoss.up
                && Roll != null && Roll == _credits && GetCurrentSection(Roll) == Index
                && SectionAt(Roll, Index) == Section;
        }

        internal static bool IsActive => Credits.creditsActive && !_leaving;

        internal static void OnScreenRequested(SystemScreen.Type target)
        {
            if (Credits.creditsActive && target != SystemScreen.Type.CREDITS)
            {
                _leaving = true;
                ScreenReader.SetReadableText(null);
            }
        }

        // Disabling the channel roll need not call ChangeSystemScreen. Conversely,
        // the next screen may have published new content by the time we poll again.
        [HarmonyPatch(typeof(Credits), "OnDisable")]
        public static class DisablePatch
        {
            public static void Postfix()
            {
                HookLedger.MarkFired(typeof(DisablePatch));
                EndSession();
            }
        }

        private static void EndSession()
        {
            if (!_leaving && _lastSection >= 0) ScreenReader.ResetContext();
            Reset();
        }

        /// <summary>
        /// Cached reference to the active Credits screen.
        /// </summary>
        /// <remarks>
        /// Resolved once per credits session instead of per frame: the quality gate for this
        /// project forbids hierarchy-wide scans in a steady-state per-frame loop, and
        /// <c>FindAnyObjectByType</c> is exactly that. The reference is cleared whenever the
        /// credits stop being active, so a second visit re-resolves it rather than reusing a
        /// destroyed object.
        /// </remarks>
        private static Credits _credits;

        /// <summary>
        /// Called each frame from Main.OnUpdate to detect section changes during auto-scroll.
        /// </summary>
        public static void Update()
        {
            if (!Credits.creditsActive)
            {
                // Leaving the credits screen: drop the cached object so the next visit
                // resolves the new instance.
                if (_leaving || _lastSection >= 0 || _credits != null) EndSession();
                return;
            }
            if (_leaving || SignalLoss.up) return;

            if (_credits == null)
            {
                _credits = Object.FindAnyObjectByType<Credits>();
                if (_credits == null) return;
            }

            int current = GetCurrentSection(_credits);
            if (current != _lastSection && current >= 0)
            {
                // A keypress can review the new section before this poll announces it.
                if (_review != null && !_review.IsCurrent()) _review = null;
                _lastSection = current;
                AnnounceSection(_credits, current);
            }
        }

        /// <summary>
        /// Resets tracking state.
        /// </summary>
        public static void Reset()
        {
            _leaving = false;
            _lastSection = -1;
            _credits = null;
            _review = null;
        }

        internal static void PrepareReview()
        {
            if (!IsActive || SignalLoss.up) return;
            if (_credits == null) _credits = Object.FindAnyObjectByType<Credits>();
            int current = _credits == null ? -1 : GetCurrentSection(_credits);
            var section = SectionAt(_credits, current);
            if (section == null)
            {
                _review = null;
                ScreenReader.SetReadableText(null);
                return;
            }

            UseSectionReview(_credits, current, section, ReadSectionText(section));
        }

        private static void UseSectionReview(Credits roll, int index, Transform section, string text, bool restart = false)
        {
            if (restart || _review == null || _review.Roll != roll || _review.Index != index
                || _review.Section != section || _review.Text != text)
                _review = new ReviewSnapshot(roll, index, section, text);
            ScreenReader.UseReadableSnapshot(_review.Text, _review.IsCurrent);
        }

        /// <summary>
        /// Reads the full contents of the current credits section aloud.
        /// </summary>
        /// <remarks>
        /// Every exit from this method speaks. F6 is a key the user presses deliberately and it
        /// previously had four paths that logged a reason to the MelonLoader log file and
        /// returned in silence: credits not active, the Credits object not found, the section
        /// index out of range, and a null section. A log file is unreachable mid-session for
        /// someone playing by ear, so all four were indistinguishable from a dead keypress or a
        /// crashed mod. An empty section now says so too, rather than reading only its heading
        /// and leaving the user unsure whether the rest failed to load.
        /// </remarks>
        public static void ReadCurrentSection()
        {
            if (!IsActive)
            {
                DebugLogger.Log(LogCategory.Handler, "CreditsHandler", "Read requested but credits not active");
                ScreenReader.SayRequested(Loc.Get("credits_unavailable"));
                return;
            }

            if (_credits == null) _credits = Object.FindAnyObjectByType<Credits>();
            var credits = _credits;
            if (credits == null)
            {
                DebugLogger.Log(LogCategory.Handler, "CreditsHandler", "Read requested but no Credits object found");
                ScreenReader.SayRequested(Loc.Get("credits_not_ready"));
                return;
            }

            int current = GetCurrentSection(credits);
            if (current < 0 || credits.sections == null || current >= credits.sections.Count)
            {
                DebugLogger.Log(LogCategory.Handler, "CreditsHandler",
                    $"Read requested but section index {current} is out of range");
                ScreenReader.SayRequested(Loc.Get("credits_not_ready"));
                return;
            }

            var section = credits.sections[current];
            if (section == null)
            {
                DebugLogger.Log(LogCategory.Handler, "CreditsHandler",
                    $"Read requested but section {current} is null");
                ScreenReader.SayRequested(Loc.Get("credits_not_ready"));
                return;
            }

            _lastSection = current;
            string text = ReadSectionText(section);
            ScreenReader.SayRequested(text);
            UseSectionReview(credits, current, section, text, restart: true);
            DebugLogger.Log(LogCategory.Handler, "CreditsHandler", $"Read section {current}");
        }

        private static string ReadSectionText(Transform section)
        {
            if (section.GetComponent<CreditsSection>() == null)
                return ReadCard(section) ?? Loc.Get("credits_not_ready");

            string title = GetSectionTitle(section) ?? Loc.Get("credits_section");
            var entries = ReadEntries(section);
            return entries.Count == 0 ? Loc.Get("credits_section_empty", title) : title + "\n" + string.Join("\n", entries);
        }

        private static Transform SectionAt(Credits roll, int index) =>
            roll != null && roll.sections != null && index >= 0 && index < roll.sections.Count ? roll.sections[index] : null;

        private static int GetCurrentSection(Credits credits)
        {
            // Access the private currentSection field via Harmony's AccessTools
            return CurrentSection?.GetValue(credits) is int index ? index : -1;
        }

        private static string ReadCard(Transform section) =>
            CreditsSpeech.Card(ReadOwnLabel(section), section.name, Loc.Get("credits_logo"));

        /// <summary>
        /// Speaks a section's heading, then its credit lines. A title card speaks its own text.
        /// </summary>
        /// <remarks>
        /// Five of the 53 entries in <c>Credits.sections</c> are not <c>CreditsSection</c>s at
        /// all, so they have no heading and no <c>Credit</c> rows to find. They are handled
        /// first, as cards. See <see cref="CreditsSpeech"/>.
        /// </remarks>
        private static void AnnounceSection(Credits credits, int sectionIndex)
        {
            if (credits.sections == null || sectionIndex < 0 || sectionIndex >= credits.sections.Count) return;

            var section = credits.sections[sectionIndex];
            if (section == null) return;

            // A section root with no CreditsSection is a title card, not a broken section.
            if (section.GetComponent<CreditsSection>() == null)
            {
                string card = ReadCard(section);
                if (!string.IsNullOrEmpty(card))
                {
                    ScreenReader.Say(card);
                }

                DebugLogger.Log(LogCategory.Handler, "CreditsHandler",
                    $"Section {sectionIndex}: card \"{card}\"");
                return;
            }

            string title = GetSectionTitle(section);
            if (!string.IsNullOrEmpty(title))
            {
                ScreenReader.Say(title);
            }

            var entries = ReadEntries(section);
            foreach (string entry in entries)
            {
                ScreenReader.SayLow(entry);
            }

            DebugLogger.Log(LogCategory.Handler, "CreditsHandler",
                $"Section {sectionIndex}: {title} ({entries.Count} entries)");
        }

        /// <summary>
        /// Reads the label drawn directly on a section root, which is how a title card carries
        /// its text. Returns null when the object draws no text of its own.
        /// </summary>
        /// <remarks>
        /// Queries <c>TMP_Text</c> rather than <c>TextMeshProUGUI</c>: the base type catches
        /// both the canvas and world-space leaf classes, and the roll uses the canvas one.
        /// <c>GetComponent</c>, not <c>GetComponentInChildren</c>, because a card's text is on
        /// the root; searching children would pick up a neighbouring section's label.
        /// </remarks>
        private static string ReadOwnLabel(Transform section)
        {
            var label = section.GetComponent<TMPro.TMP_Text>();
            if (label == null) return null;

            return label.text;
        }

        /// <summary>
        /// Collects the spoken credit lines inside one section, in visual order.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>Credit</c> carries two text pairs. <c>role</c>/<c>person</c> are the layout
        /// fields the game restyles per credit type, while <c>roleTextField</c> and
        /// <c>nameTextField</c> are the ones <c>Credit.SetText</c> actually assigns the
        /// localized role and the person's name to, so those are the fields read here.
        /// Names can carry TextMeshPro casing markup such as
        /// <c>&lt;uppercase&gt;</c>, which <see cref="UiText.Clean"/> removes.
        /// </para>
        /// <para>
        /// Inactive rows are included, but not for the reason first assumed. An earlier version
        /// blamed the five silent sections on inactive GameObjects hiding their rows from
        /// <c>GetComponentsInChildren</c>; that was wrong, and is archived in
        /// <c>docs/archive-1.2.0-defects.md</c>. Entries 0 to 4 have no <c>Credit</c> rows to
        /// find at all, inactive or otherwise: they are title cards.
        /// </para>
        /// <para>
        /// As shipped, none of the 228 rows under <c>Credits.sections</c> is deactivated, so
        /// <c>includeInactive</c> changes nothing today; it is kept as insurance against an
        /// update parking a row under a switched-off object, which is exactly the authoring
        /// habit that left the stale headings behind. Counts from
        /// <c>tools/credits-asset-probe.py</c>. A row's own visibility is deliberately not
        /// filtered here: unlike a heading, a hidden row has no wrong-text failure mode, and
        /// dropping a real name is the worse outcome.
        /// </para>
        /// <para>
        /// Including inactive rows can surface credits scoped to another platform:
        /// <c>CreditObject.platform</c> has PLAYDATE, PC_CONSOLE and MOBILE variants. Nothing in
        /// the shipped game reads that field at runtime, so it cannot be used to filter here,
        /// and reading a few extra names is the better failure than losing five sections
        /// entirely.
        /// </para>
        /// </remarks>
        private static List<string> ReadEntries(Transform section)
        {
            var entries = new List<string>();

            var credits = section.GetComponentsInChildren<Credit>(true);
            if (credits == null) return entries;

            string template = Loc.Get("credits_entry");

            foreach (var credit in credits)
            {
                if (credit == null) continue;

                string role = credit.roleTextField != null ? credit.roleTextField.text : null;
                string person = credit.nameTextField != null ? credit.nameTextField.text : null;

                string line = CreditsSpeech.Row(role, person, template);
                if (!string.IsNullOrEmpty(line)) entries.Add(line);
            }

            return entries;
        }

        /// <summary>
        /// Reads a section's heading. Returns null when the section has none to announce.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The game fills <c>titleText</c> in <c>CreditsSection.SetHeader</c> from whichever of
        /// <c>showObject</c> or <c>categoryStringObject</c> is assigned. When a section has
        /// neither, <c>SetHeader</c> leaves <c>titleText</c> at whatever the prefab shipped, so
        /// the rendered field can be blank on a section that does have a heading to give. The
        /// source objects are therefore a fallback, not an error path.
        /// </para>
        /// <para>
        /// The rendered field is only trusted when it is actually on screen. Sections 48, 49,
        /// 50 and 52 keep a stale "Do You Party?" heading in a deactivated <c>Title</c> object
        /// and have no source object for <c>SetHeader</c> to overwrite it from, so the leftover
        /// text survives to runtime while a sighted player sees no heading at all. Verified by
        /// <c>tools/credits-asset-probe.py</c>. Visibility is passed to
        /// <see cref="CreditsSpeech.Heading"/> rather than decided here.
        /// </para>
        /// </remarks>
        private static string GetSectionTitle(Transform sectionRoot)
        {
            if (sectionRoot == null) return null;

            var section = sectionRoot.GetComponent<CreditsSection>();
            if (section == null) return null;

            string label = null;
            bool labelShown = false;

            var titleField = AccessTools.Field(typeof(CreditsSection), "titleText");
            if (titleField != null)
            {
                var titleTmp = titleField.GetValue(section) as TMPro.TMP_Text;
                if (titleTmp != null)
                {
                    label = titleTmp.text;
                    // Drawn only if the renderer is enabled and no parent is switched off.
                    labelShown = titleTmp.enabled && titleTmp.gameObject.activeInHierarchy;
                }
            }

            return CreditsSpeech.Heading(label, labelShown, ReadHeaderSource(section));
        }

        /// <summary>
        /// Reads the localized heading a section was configured with, bypassing the rendered
        /// text field. Returns null when the section has no source object assigned.
        /// </summary>
        private static string ReadHeaderSource(CreditsSection section)
        {
            // A show-specific section titles itself from the show it credits.
            var showField = AccessTools.Field(typeof(CreditsSection), "showObject");
            if (showField != null)
            {
                var show = showField.GetValue(section) as ShowObject;
                if (show != null && show.title != null)
                {
                    string title = SafeGet(show.title);
                    if (!string.IsNullOrEmpty(title)) return title;
                }
            }

            // A category section titles itself from a standalone localized string.
            var categoryField = AccessTools.Field(typeof(CreditsSection), "categoryStringObject");
            if (categoryField != null)
            {
                var category = categoryField.GetValue(section) as LocalizedStringObject;
                if (category != null && category.localizedString != null)
                {
                    string title = SafeGet(category.localizedString);
                    if (!string.IsNullOrEmpty(title)) return title;
                }
            }

            // Last resort: the editor-facing category id. Not localized, but a named section
            // heading reads better than silence.
            var idField = AccessTools.Field(typeof(CreditsSection), "categoryId");
            if (idField != null)
            {
                return idField.GetValue(section) as string;
            }

            return null;
        }

        /// <summary>
        /// Resolves a localized string without letting a lookup failure abort the roll.
        /// </summary>
        /// <remarks>
        /// <c>LocalizedString</c> is a dictionary of language to text; <c>Get</c> is the
        /// NobleRobot extension that picks the current language with fallbacks. The context
        /// argument only steers the warning the game logs on a miss, so it is left null.
        /// </remarks>
        private static string SafeGet(LocalizedString localized)
        {
            try
            {
                return localized.Get(null, null);
            }
            catch
            {
                // A missing localization entry must not stop the credits being read.
                return null;
            }
        }
    }
}
