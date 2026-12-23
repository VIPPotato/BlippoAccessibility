using System;
using HarmonyLib;

namespace BlippoAccess
{
    /// <summary>
    /// Re-applies the viewer's stored volume levels and aural mode at startup, working around a
    /// base-game bug that leaves the audio at its defaults while the settings menu displays the
    /// stored values.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This is not an accessibility feature. It is a base-game defect that happens to be
    /// invisible to a sighted player who never looks at the settings menu, and inaudible as a
    /// cause to anyone who does: the menu shows the right numbers, so the sound is wrong for no
    /// reason the player can see. It is fixed here because the mod is already in the process.
    /// </para>
    /// <para>
    /// The cause is that the side effects live in the property setters while only the
    /// backing fields are serialized. <c>ViewerData_v1.volumeMain</c>'s setter calls
    /// <c>Bookshelf.instance.busMain.setVolume</c> and <c>auralMode</c>'s setter activates one
    /// of <c>Bookshelf.instance.auralModeGameTriggers</c>, but loading a save assigns
    /// <c>_volumeMain</c> and <c>_auralMode</c> directly, so no setter ever runs.
    /// <c>ViewerDataLoader.Awake</c> re-applies language only, and nothing in the game
    /// implements a deserialization callback. Re-selecting a menu row fixes the sound for that
    /// session, which is the player-visible shape of the bug.
    /// </para>
    /// <para>
    /// Captions escape this because <c>VideoCaptions.OnEnable</c> reads the stored value itself;
    /// fullscreen escapes it through an explicit write-back on menu entry and quit. Volume and
    /// aural mode have neither, and all four volume categories are affected, not just the main
    /// bus.
    /// </para>
    /// <para>
    /// ORDER MATTERS. The volume setters dereference <c>Bookshelf.instance.busMain</c> and the
    /// aural-mode setter enumerates <c>Bookshelf.instance.auralModeGameTriggers</c>, so running
    /// before <c>Bookshelf.Awake</c> has assigned <c>instance</c> and resolved the buses throws
    /// from inside a property setter. Unity does not order <c>Awake</c> between two unrelated
    /// components, so neither loader can be assumed to run first: both are hooked, each attempt
    /// checks that both halves are present, and whichever runs second is the one that applies.
    /// </para>
    /// <para>
    /// It re-applies on every <c>Bookshelf.Awake</c> rather than once per session on purpose.
    /// <c>Bookshelf</c> is scene-owned — nothing calls <c>DontDestroyOnLoad</c> on it — so its
    /// <c>auralModeGameTriggers</c> are fresh scene objects after a scene change and sit in
    /// their scene-default state again.
    /// </para>
    /// </remarks>
    public static class AudioSettingsRestore
    {
        /// <summary>
        /// Pushes every stored audio setting back through its own property setter, when both the
        /// loaded data and a ready <see cref="Bookshelf"/> are available.
        /// </summary>
        /// <remarks>
        /// Safe to call more than once: each assignment writes the value the game already holds,
        /// so the only effect is the setter's side effect on FMOD and on the trigger objects.
        /// </remarks>
        public static void ApplyIfReady(string reason)
        {
            var data = ViewerData_v1.current;
            if (data is null) return;

            // Bookshelf is a MonoBehaviour, so this must be an explicit == null comparison:
            // Unity overloads operator== to report a destroyed object as null, and ?. / ??
            // bypass that overload and would let a destroyed Bookshelf through.
            if (Bookshelf.instance == null) return;

            int applied = 0;

            // Each category is assigned separately so one failing bus cannot cost the others.
            // Reading then writing the SAME value is the entire point: the getter returns the
            // deserialized backing field and the setter carries the side effect that loading
            // skipped. This is deliberately not a no-op.
            applied += ApplyVolume("volumeMain",
                () => data.volumeMain, v => data.volumeMain = v);
            applied += ApplyVolume("volumePrograms",
                () => data.volumePrograms, v => data.volumePrograms = v);
            applied += ApplyVolume("volumeGuideAndMenuMusic",
                () => data.volumeGuideAndMenuMusic, v => data.volumeGuideAndMenuMusic = v);
            applied += ApplyVolume("volumeEffects",
                () => data.volumeEffects, v => data.volumeEffects = v);

            applied += ApplyAuralMode(data);

            DebugLogger.Log(LogCategory.Handler, "AudioSettingsRestore",
                $"Re-applied {applied} of 5 stored audio settings ({reason})");
        }

        /// <summary>
        /// Re-assigns one volume category through its property. Returns 1 on success, 0 on
        /// failure.
        /// </summary>
        private static int ApplyVolume(string name,
                                      Func<ViewerData.Volume> read,
                                      Action<ViewerData.Volume> write)
        {
            try
            {
                var stored = read();
                write(stored);
                DebugLogger.Log(LogCategory.Game, "AudioSettingsRestore", $"{name} = {stored}");
                return 1;
            }
            catch (Exception ex)
            {
                // The setter reaches into FMOD through Bookshelf's bus handles, so this is an
                // external call: a failure is logged and named rather than left silent.
                DebugLogger.Log(LogCategory.Handler, "AudioSettingsRestore",
                    $"Could not re-apply {name}: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Re-assigns the aural mode through its property. Returns 1 on success, 0 on failure.
        /// </summary>
        /// <remarks>
        /// Checked separately from the volumes because its setter enumerates a dictionary of
        /// scene GameObjects rather than touching a bus, so it fails for different reasons.
        /// </remarks>
        private static int ApplyAuralMode(ViewerData_v1 data)
        {
            if (Bookshelf.instance.auralModeGameTriggers == null)
            {
                DebugLogger.Log(LogCategory.Handler, "AudioSettingsRestore",
                    "Bookshelf.auralModeGameTriggers is null; aural mode not re-applied");
                return 0;
            }

            try
            {
                var stored = data.auralMode;
                data.auralMode = stored;
                DebugLogger.Log(LogCategory.Game, "AudioSettingsRestore", $"auralMode = {stored}");
                return 1;
            }
            catch (Exception ex)
            {
                DebugLogger.Log(LogCategory.Handler, "AudioSettingsRestore",
                    $"Could not re-apply auralMode: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// Runs after the scene's Bookshelf has resolved its FMOD buses.
        /// </summary>
        [HarmonyPatch(typeof(Bookshelf), "Awake")]
        public static class BookshelfAwakePatch
        {
            public static void Postfix()
            {
                ApplyIfReady("Bookshelf.Awake");
            }
        }

        /// <summary>
        /// Runs after the game has loaded or created the viewer data.
        /// </summary>
        /// <remarks>
        /// Needed in addition to the <see cref="BookshelfAwakePatch"/> because Unity does not
        /// order <c>Awake</c> between the two components: when this one runs second it is the
        /// only chance to apply the settings before the player hears anything.
        /// </remarks>
        [HarmonyPatch(typeof(ViewerDataLoader), "Awake")]
        public static class ViewerDataLoaderAwakePatch
        {
            public static void Postfix()
            {
                ApplyIfReady("ViewerDataLoader.Awake");
            }
        }
    }
}
