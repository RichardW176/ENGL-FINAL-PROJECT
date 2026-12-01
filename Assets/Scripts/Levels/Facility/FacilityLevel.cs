using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// The frame story: the intake room where she wakes, the long hall with a door for each memory, and the
    /// release hall at the far end. One scene, entered at five different stages.
    /// </summary>
    public class FacilityLevel : LevelBase
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [Header("Spawns")]
        public Transform spawnIntake;
        public Transform spawnHall;
        public Transform titleView;

        [Header("Intake")]
        public SlidingDoor intakeDoor;
        public Transform mirrorPoint;
        public Transform mirrorLook;
        public Interactable intakeConsole;
        public Transform intakeConsoleView;
        public IntakePuzzle intakePuzzle;
        public TextMeshPro intakeConsoleText;

        [Header("Hall")]
        public MemoryDoor[] doors = new MemoryDoor[3];
        public SlidingDoor[] partitions = new SlidingDoor[3];
        public WallDisplay[] displays;
        public Light[] hallLights;
        public Renderer[] accentStrips;
        public Transform[] shutters;
        public Transform hallStart;
        public Transform windowPoint;

        [Header("Release")]
        public Interactable terminal;
        public Transform terminalView;
        public ReleaseTerminal releaseTerminal;
        public SlidingDoor releaseGate;
        public GameObject gateLight;
        public Transform gateThreshold;
        public SlidingDoor hiddenExit;
        public GameObject exitPassage;
        public Transform exitEntrance;
        public Transform exitThreshold;
        public Light[] releaseLights;
        public Light exitLight;
        public Light sun;
        public Atmosphere air;
        [Tooltip("The shafts of sunlight inside each window. Each is scaled along its local X as the shutter above it comes down.")]
        public Transform[] windowBeams;
        public TextMeshPro gateText;

        Vector3[] shutterHome;
        float[] lightBase;
        Color ambientSky, ambientEquator, ambientGround, hazeBase;
        MaterialPropertyBlock block;

        // ------------------------------------------------------------------ setup
        void Init()
        {
            if (shutterHome != null) return;
            block = new MaterialPropertyBlock();
            shutterHome = new Vector3[shutters != null ? shutters.Length : 0];
            for (int i = 0; i < shutterHome.Length; i++) shutterHome[i] = shutters[i].localPosition;
            lightBase = new float[hallLights != null ? hallLights.Length : 0];
            for (int i = 0; i < lightBase.Length; i++) lightBase[i] = hallLights[i].intensity;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            if (air != null) hazeBase = air.settings.hazeColor;
        }

        static Stage ArrivalStage(int door) => door == 0 ? Stage.HallToShore : door == 1 ? Stage.HallToMirror : Stage.Release;

        public override void Prepare(Stage stage)
        {
            Init();
            spawn = stage switch
            {
                Stage.Intake => spawnIntake,
                Stage.HallToHome => spawnHall,
                Stage.HallToShore => doors[0].arrivePoint,
                Stage.HallToMirror => doors[1].arrivePoint,
                _ => doors[2].arrivePoint,
            };
            music = stage == Stage.Release ? "mus_facility" : "mus_facility";
            ambience = "amb_facility";
            base.Prepare(stage);

            intakeDoor.SetOpen(stage > Stage.Intake, true);
            for (int i = 0; i < partitions.Length; i++) partitions[i].SetOpen(stage > ArrivalStage(i), true);
            for (int i = 0; i < doors.Length; i++)
            {
                var status = State.Get(doors[i].memory);
                doors[i].SetState(status == MemoryStatus.Kept ? MemoryDoorState.Retained
                    : status == MemoryStatus.Lost ? MemoryDoorState.Cleaned : MemoryDoorState.Dormant);
            }
            releaseGate.SetOpen(false, true);
            hiddenExit.SetOpen(false, true);
            if (gateLight != null) gateLight.SetActive(false);
            if (exitPassage != null) exitPassage.SetActive(false);
            intakeConsole.available = false;
            terminal.available = false;
            ApplyStanding();

            if (stage == Stage.Intake)
            {
                Player.SetControl(false, false);
                G.Fader.SetEyes(0f);
                Hud.Profile.SetVisibleInstant(false);
            }
        }

        public override void PrepareTitle()
        {
            Init();
            Player.Teleport(titleView);
            Player.SetControl(false, false);
            intakeDoor.SetOpen(true, true);
            foreach (var p in partitions) p.SetOpen(true, true);
            for (int i = 0; i < doors.Length; i++) doors[i].SetState(MemoryDoorState.Dormant);
            releaseGate.SetOpen(false, true);
            hiddenExit.SetOpen(false, true);
            if (exitPassage != null) exitPassage.SetActive(false);
            if (gateLight != null) gateLight.SetActive(false);
            var blank = new GameState();
            foreach (var d in displays) d.Refresh(blank, "A place has been reserved for you.");
            ApplyStandingValue(100);
        }

        /// <summary>The hall reacts to her standing: lights cool and dim, window shutters close, screens change their tone.</summary>
        void ApplyStanding()
        {
            int standing = State.Standing;
            ApplyStandingValue(standing);
            string message = standing >= 100 ? "A place has been reserved for you."
                : standing >= 80 ? "Your reservation is under review."
                : standing >= 60 ? "Your reservation is at risk."
                : standing >= 40 ? "Your reservation has been suspended."
                : "No reservation on file.";
            foreach (var d in displays) d.Refresh(State, message);
        }

        void ApplyStandingValue(int standing)
        {
            float lost = 1f - Mathf.Clamp01((standing - 20f) / 80f);   // 0 at 100%, 1 at 20%
            Color tint = Color.Lerp(new Color(0.86f, 1f, 0.98f), new Color(1f, 0.86f, 0.74f), lost);
            for (int i = 0; i < hallLights.Length; i++)
            {
                hallLights[i].color = tint;
                hallLights[i].intensity = lightBase[i] * Mathf.Lerp(1f, 0.62f, lost);
            }
            Color accent = Color.Lerp(UI.C.Teal, UI.C.Amber, Mathf.SmoothStep(0f, 1f, lost)) * Mathf.Lerp(2.6f, 1.6f, lost);
            foreach (var r in accentStrips)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, accent);
                r.SetPropertyBlock(block);
            }
            for (int i = 0; i < shutters.Length; i++)
                shutters[i].localPosition = shutterHome[i] + Vector3.down * (2.5f * lost);

            // With the shutters down the hall loses its daylight: the shafts of sun close from the top,
            // and the shade and the air go dim and warm.
            if (windowBeams != null)
                foreach (var beam in windowBeams)
                {
                    if (beam == null) continue;
                    beam.localScale = new Vector3(Mathf.Max(0.001f, 1f - lost), 1f, 1f);
                    beam.gameObject.SetActive(lost < 0.97f);
                }
            Color cast = Color.Lerp(Color.white, new Color(1f, 0.9f, 0.8f), lost) * Mathf.Lerp(1f, 0.62f, lost);
            RenderSettings.ambientSkyColor = ambientSky * cast;
            RenderSettings.ambientEquatorColor = ambientEquator * cast;
            RenderSettings.ambientGroundColor = ambientGround * cast;
            if (air != null) air.settings.hazeColor = hazeBase * cast;
        }

        // ------------------------------------------------------------------ intro
        public override IEnumerator Intro(Stage stage)
        {
            if (stage != Stage.Intake)
            {
                yield return G.Fader.FadeTo(Color.white, 0f, 1.7f);
                yield break;
            }

            if (Game.DevFast)
            {
                G.Fader.SetEyes(1f);
                yield return G.Fader.FadeTo(Color.black, 0f, 0.3f);
                yield break;
            }

            // Boot text over black, then her eyes open.
            var cards = G.Cards;
            cards.ShowInstant(Color.black);
            G.Fader.Set(Color.black, 0f);
            yield return Tween.Wait(0.6f, true);
            var head = cards.Add("CLARITY SETUP", 22f, UI.C.Teal, FontKind.MonoBold, 0f, TextAlignmentOptions.Left, 10f);
            yield return cards.Type(head, 30f);
            yield return Tween.Wait(0.5f, true);
            string[] lines =
            {
                "Preparing a clean install…",
                "Checking for previous installations…  11 found",
                "Removing previous installation…  done",
                "Step 1 of 5  —  Intake",
            };
            for (int i = 0; i < lines.Length; i++)
            {
                var l = cards.Add(lines[i], 22f, i == 1 || i == 2 ? UI.C.Mist.A(0.75f) : UI.C.Paper, FontKind.Mono, i == 0 ? 26f : 12f, TextAlignmentOptions.Left);
                yield return cards.Type(l, 44f);
                yield return Tween.Wait(i == lines.Length - 1 ? 0.9f : 0.45f, true);
            }
            Audio.Sfx("boot_chime", 0.8f);
            yield return Tween.Wait(1.4f, true);
            yield return cards.Hide(0.9f);
            Audio.Sfx("wake_swell", 0.7f);
            yield return G.Fader.OpenEyes(3.4f);
        }

        // ------------------------------------------------------------------ script
        public override IEnumerator Run(Stage stage)
        {
            switch (stage)
            {
                case Stage.Intake:
                    yield return Intake();
                    yield return HallToHome();
                    break;
                case Stage.HallToHome:
                    yield return HallToHome();
                    break;
                case Stage.HallToShore:
                    yield return HallAfter(0, Stage.Shore);
                    break;
                case Stage.HallToMirror:
                    yield return HallAfter(1, Stage.Mirror);
                    break;
                default:
                    yield return Release();
                    break;
            }
        }

        IEnumerator Intake()
        {
            if (Game.DevFast)
            {
                State.appearanceStandardized = true;
                G.RefreshAppearance(false);
                Hud.Profile.SetVisibleInstant(true);
                Player.SetControl(true, true);
            }
            else
            {
                yield return IntakeWake();
            }

            bool used = false;
            intakeConsole.available = true;
            intakeConsole.onInteract = _ => used = true;
            Hud.SetObjective("Use the intake console");
            G.Narrator.Queue(Speakers.Clarity, "The console by the door will show you one. Go ahead.");
            yield return Tween.Until(() => used);
            intakeConsole.available = false;
            Hud.SetObjective(null);
            G.Narrator.Clear();

            // The puzzle
            G.Interactor.Locked = true;
            G.UiMode = true;
            G.Narrator.AllowSkip = false;
            yield return Player.EnterFocus(intakeConsoleView, 46f, 1f);
            G.Narrator.Queue(Speakers.Clarity, "See? It's in pieces. You don't need to do anything.");
            G.Narrator.Queue(Speakers.Clarity, "In a moment, auto-fix will remove whatever doesn't fit.");
            var nudges = StartCoroutine(IntakeNudges());
            yield return intakePuzzle.Play();
            StopCoroutine(nudges);
            G.Narrator.Clear();
            G.UiMode = false;
            G.Narrator.AllowSkip = true;
            yield return Player.ExitFocus();
            G.Interactor.Locked = false;

            bool kept = intakePuzzle.Kept;
            if (intakeConsoleText != null) intakeConsoleText.text = "MEMORY 00\n<size=60%>" + (kept ? "RETAINED" : "CLEANED") + "</size>";
            G.ResolveMemory(MemoryId.Porch, kept, intakePuzzle.Integrity);
            ApplyStanding();
            if (kept)
            {
                Hud.Toast(ToastKind.Kept, "STANDARDIZATION REVERTED", "Source memory retained  ·  hair: original", 6f);
                if (intakePuzzle.Perfect)
                {
                    yield return Clarity("Oh.");
                    yield return Clarity("You put it back together. There was nothing left for auto-fix to remove.");
                }
                else
                {
                    yield return Clarity("There. Auto-fix removed what didn't fit.");
                    yield return Clarity("Some of it was still in order. Enough to count as retained, I'm afraid.");
                }
                yield return Clarity("That's permitted. You are allowed to keep things.");
                yield return Clarity("I do have to note it. Retained items lower your release eligibility.");
                yield return Clarity("Every memory you keep is a reason the future might not have room for you.");
            }
            else
            {
                yield return Clarity("There. All gone. Doesn't that feel lighter?");
                yield return Clarity("Your eligibility is perfect, by the way. One hundred percent.");
                yield return Clarity("That is how this works. The less you carry, the more room the future has for you.");
            }
            G.Narrator.Queue(Speakers.Clarity, "No need to decide anything yet. Let's continue.");
            intakeDoor.SetOpen(true);
            G.SetStage(Stage.HallToHome);
        }

        /// <summary>Waking up: look, walk, the mirror, and the first correction.</summary>
        IEnumerator IntakeWake()
        {
            Player.SetControl(false, true);
            yield return Wait(0.5f);
            yield return Clarity("Good morning.");
            yield return Clarity("You've been asleep for a while. That's normal. Take a moment.");
            Hud.ShowHint("look", G.Input.LookGlyph, "Look around");
            float a0 = Player.AngleLooked;
            yield return Tween.Until(() => Player.AngleLooked - a0 > 70f, 9f);
            Hud.HideHint("look");
            yield return Clarity("I'm Clarity. I'll be guiding your release.");
            yield return Clarity("There is a place reserved for you in the future. Today we get you ready for it.");

            Player.SetControl(true, true);
            Hud.ShowHint("move", G.Input.MoveGlyph, "Move");
            float d0 = Player.DistanceWalked;
            yield return Tween.Until(() => Player.DistanceWalked - d0 > 1.2f, 14f);
            Hud.HideHint("move");
            yield return Clarity("Good. Motor functions are lovely.");
            yield return Clarity("Before anything else, come and see yourself. The mirror, on your left.");
            Hud.SetObjective("Look in the mirror");
            yield return Tween.Until(() => Near(mirrorPoint, 1.8f) && Facing(mirrorLook.position, 42f));
            Hud.SetObjective(null);

            Audio.Sfx("ui_confirm", 0.7f);
            Hud.Profile.Show();
            yield return Clarity("There you are.");
            yield return Clarity("That's your profile, in the corner. I'll keep it up to date as we go.");
            yield return Wait(0.9f);
            yield return Clarity("We'll start with something small. Appearance standardization.");

            // The first correction happens to her without asking.
            State.appearanceStandardized = true;
            G.RefreshAppearance(true);
            Hud.Profile.Scan(UI.C.Teal);
            Audio.Sfx("correction", 0.9f);
            G.Post.Glitch(0.45f, 0.5f);
            G.Fx.Flash(UI.C.Teal, 0.14f, 0.6f);
            Hud.Toast(ToastKind.Lost, "APPEARANCE STANDARDIZED", "Profile corrected  ·  hair: default", 5f);
            yield return Wait(2.6f);
            yield return Clarity("There. Much simpler to maintain.");
            yield return Clarity("That was the easy part. The rest is on the inside.");
            yield return Clarity("You're carrying corrupted memories. Fragments. Things that won't fit where you're going.");
        }

        IEnumerator IntakeNudges()
        {
            yield return Tween.Until(() => intakePuzzle.TimeLeft < 42f && intakePuzzle.TimeLeft > 0f);
            G.Narrator.Queue(Speakers.Clarity, "Really, you can let it go. It's only a morning.");
            yield return Tween.Until(() => intakePuzzle.TimeLeft < 14f);
            G.Narrator.Queue(Speakers.Clarity, "Auto-fix is starting shortly.");
        }

        IEnumerator HallToHome()
        {
            var door = doors[0];
            door.SetState(MemoryDoorState.Ready);
            bool entered = false;
            door.interactable.onInteract = _ => entered = true;
            Hud.SetObjective("Continue down the hall");
            var talk = StartCoroutine(HallToHomeTalk(door));
            yield return Tween.Until(() => entered);
            StopCoroutine(talk);
            yield return EnterMemory(door, Stage.Home);
        }

        IEnumerator HallToHomeTalk(MemoryDoor door)
        {
            yield return Tween.Until(() => Player.transform.position.z > hallStart.position.z);
            yield return G.Narrator.WaitUntilQuiet();
            yield return Clarity("This way. Three more files, then release.");
            yield return Clarity("That's it, at the far end of the hall. Your future. Clean, bright, everything provided.");
            if (State.Kept(MemoryId.Porch)) yield return Clarity("It's reserved in your name. Well — in your designation.");
            var window = StartCoroutine(WindowRemark());
            yield return UntilNear(door.arrivePoint, 5f);
            StopCoroutine(window);
            yield return G.Narrator.WaitUntilQuiet();
            yield return Clarity("First file. It's labeled ‘home.’ Unverified persons. Unlisted substances. A great deal of noise.");
            Hud.SetObjective("Enter the memory: HOME");
            yield return Clarity("Step inside. I'll replace it with a standard nutrition memory. You won't have to do a thing.");
        }

        IEnumerator WindowRemark()
        {
            yield return Tween.Until(() => Near(windowPoint, 2.6f) && Player.cam.transform.forward.x > 0.5f);
            yield return G.Narrator.WaitUntilQuiet();
            yield return Clarity("Go on, look. Everyone out there arrived the way you will. Light.");
        }

        /// <summary>Coming back out of a memory: react to how it went, then send her on to the next door.</summary>
        IEnumerator HallAfter(int finishedDoor, Stage nextStage)
        {
            var next = doors[finishedDoor + 1];
            var memory = doors[finishedDoor].memory;
            bool kept = State.Kept(memory);
            next.SetState(MemoryDoorState.Ready);
            bool entered = false;
            next.interactable.onInteract = _ => entered = true;
            yield return Wait(0.7f);
            partitions[finishedDoor].SetOpen(true);
            Hud.SetObjective("Continue to the next memory");
            var talk = StartCoroutine(finishedDoor == 0 ? AfterHomeTalk(kept, next) : AfterShoreTalk(kept, next));
            yield return Tween.Until(() => entered);
            StopCoroutine(talk);
            yield return EnterMemory(next, nextStage);
        }

        IEnumerator AfterHomeTalk(bool kept, MemoryDoor next)
        {
            yield return Wait(1.2f);
            if (kept)
            {
                yield return Clarity("Your eligibility is down again. I want to be honest with you: the future has standards.");
                yield return Clarity("Look at the screens. They've started calling your reservation a review.");
            }
            else
            {
                yield return Clarity("You're doing beautifully. Look at that number.");
                yield return Clarity("And look at you. So much easier on the eyes.");
            }
            yield return UntilNear(next.arrivePoint, 5f);
            yield return G.Narrator.WaitUntilQuiet();
            yield return Clarity("This next one puzzles me. It has no source. No date, no location, no author.");
            yield return Clarity("You have never been near an ocean. And yet it takes up so much room.");
            Hud.SetObjective("Enter the memory: THE SHORE");
            yield return Clarity("Step in and let the tide have it.");
        }

        IEnumerator AfterShoreTalk(bool kept, MemoryDoor next)
        {
            yield return Wait(1.2f);
            int keptCount = State.KeptCount;
            if (keptCount >= 2)
            {
                yield return Clarity("I'll be direct. At this number, release is no longer guaranteed.");
                yield return Clarity("You could still fix that. Everything you're holding can be set down.");
            }
            else if (keptCount == 1)
            {
                yield return Clarity("Nearly there. One small thing still weighing on you, but nearly there.");
            }
            else
            {
                yield return Clarity("Nearly there. You are becoming exactly who the future needs.");
            }
            yield return UntilNear(next.arrivePoint, 5f);
            yield return G.Narrator.WaitUntilQuiet();
            yield return Clarity("Last file. This one is self-referential. A reflection that kept a copy.");
            Hud.SetObjective("Enter the memory: THE MIRROR");
            yield return Clarity("It's a simple check. A healthy mind agrees with its reflection.");
        }

        IEnumerator EnterMemory(MemoryDoor door, Stage next)
        {
            Player.SetControl(false, false);
            G.Interactor.Locked = true;
            G.Narrator.Clear();
            Hud.SetObjective(null);
            door.OpenToMemory();
            Audio.Sfx("transition_whoosh", 0.9f);
            yield return Wait(0.55f);
            G.GoTo(next, Color.white, 1.3f);
        }

        // ------------------------------------------------------------------ release
        IEnumerator Release()
        {
            yield return Wait(0.7f);
            partitions[2].SetOpen(true);
            bool used = false;
            terminal.available = true;
            terminal.onInteract = _ => used = true;
            Hud.SetObjective("Use the release terminal");
            var talk = StartCoroutine(ReleaseTalk());
            yield return Tween.Until(() => used);
            StopCoroutine(talk);
            G.Narrator.Clear();
            terminal.available = false;
            Hud.SetObjective(null);

            G.Interactor.Locked = true;
            G.UiMode = true;
            G.Narrator.AllowSkip = false;
            Audio.Music("mus_release", 2.5f);
            yield return Player.EnterFocus(terminalView, 46f, 1.1f);
            yield return releaseTerminal.Play();
            G.UiMode = false;
            G.Narrator.AllowSkip = true;
            ApplyStanding();

            if (releaseTerminal.Outcome == ReleaseOutcome.Clean) yield return CleanEnding();
            else yield return RefusalEnding();
        }

        IEnumerator ReleaseTalk()
        {
            yield return Wait(1.2f);
            int kept = State.KeptCount;
            if (State.Kept(MemoryId.Mirror)) yield return Clarity("…You were not supposed to come out of there with her.");
            if (kept == 0)
            {
                yield return Clarity("And that's everything. Look at you. Nothing left to weigh you down.");
                yield return Clarity("One step left. The release form, in the hall ahead.");
            }
            else
            {
                yield return Clarity("That's every file reviewed. One step left: the release form.");
                yield return Clarity("You've kept " + (kept == 1 ? "one item" : kept + " items") + ". The form will let you fix that.");
            }
        }

        // ------------------------------------------------------------------ endings
        IEnumerator CleanEnding()
        {
            Audio.Music("mus_clean", 3f);
            yield return Player.ExitFocus(0.8f);
            G.Interactor.Locked = true;
            releaseGate.SetOpen(true);
            if (gateLight != null) gateLight.SetActive(true);
            if (air != null) air.FadeDensity(1.35f, 6f);   // the light from the gate fills the hall
            Audio.Sfx("gate_open", 0.9f);
            yield return Wait(1.2f);
            Hud.SetObjective("Walk into the future");
            G.Narrator.Queue(Speakers.Clarity, "The gate is open. Go on.");
            G.Narrator.Queue(Speakers.Clarity, "You'll fit right in.");
            yield return Tween.Until(() => Player.transform.position.z > gateThreshold.position.z);
            Player.SetControl(false, false);
            Hud.SetObjective(null);
            yield return G.Fader.FadeTo(Color.white, 1f, 2.6f);
            G.Narrator.Clear();
            Hud.SetVisible(false);
            Hud.Profile.Hide();

            var cards = G.Cards;
            Color ink = UI.C.Ink, soft = UI.C.Slate.A(0.75f);
            cards.ShowInstant(Color.white);
            G.Fader.Set(Color.white, 0f);
            yield return Tween.Wait(1.2f, true);
            Audio.Ui("boot_chime", 0.7f);
            yield return cards.Line("CLARITY SETUP", 16f, UI.C.TealDeep, FontKind.MonoBold, 0f, 1f, 0.5f, 10f);
            yield return cards.Line("Installation complete.", 64f, ink, FontKind.Sans, 22f, 1.4f, 1.4f);
            yield return cards.Line("Retained: 0 of 4", 22f, soft, FontKind.Mono, 26f, 1f, 0.9f);
            yield return cards.Line("Welcome to the future, " + Story.Designation + ".", 30f, ink, FontKind.Sans, 46f, 1.3f, 1.5f);
            yield return cards.Line("You fit perfectly.", 30f, ink, FontKind.Sans, 8f, 1.3f, 3f);
            yield return cards.ClearLines(1.4f);
            yield return Tween.Wait(0.8f, true);
            // What is left of the first memory.
            yield return cards.Line(Narrator.Format("“There. Now you look like [[yourself]].”"), 34f, soft, FontKind.SansItalic, 0f, 2f, 4f);
            yield return cards.ClearLines(1.6f);
            yield return Closing();
        }

        IEnumerator RefusalEnding()
        {
            // The installer is dead. The facility goes dark, and something that was always there shows itself.
            Audio.Music(null, 1.5f);
            Audio.Ambience("amb_wind", 4f, 0.5f);
            foreach (var l in releaseLights) if (l != null) StartCoroutine(Dim(l, 0.12f, 1.6f));
            G.Post.SetVignette(0.7f, 2f);
            G.Post.SetDark(0.8f, 1.8f);
            if (air != null) air.FadeTint(new Color(0.5f, 0.53f, 0.6f), 1.8f);
            yield return Player.ExitFocus(0.9f);
            G.Interactor.Locked = true;
            Player.SetControl(false, false);
            yield return Wait(1.3f);

            if (exitPassage != null) exitPassage.SetActive(true);
            hiddenExit.SetOpen(true);
            Audio.Sfx("exit_reveal", 0.9f);
            if (exitLight != null) StartCoroutine(Tween.Run(2.4f, k => exitLight.intensity = Mathf.Lerp(0f, 5f, k)));
            yield return Player.TurnTo(exitEntrance.position + Vector3.up * 1.4f, 1.9f);
            yield return Wait(0.6f);
            Player.SetControl(true, true);
            Hud.SetObjective("There is another way out");

            // The facility's interface falls away as she leaves it behind.
            yield return Tween.Until(() => Near(exitEntrance, 1.6f));
            Hud.SetObjective(null);
            G.Post.SetDark(0f, 4f);   // out of the facility's dark and into the passage's own light
            Audio.Music("mus_exit", 5f);
            Hud.Profile.Hide();
            var voices = new List<(Speaker, string)>();
            if (State.Kept(MemoryId.Porch)) voices.Add((Speakers.Mama, "There. Now you look like yourself."));
            if (State.Kept(MemoryId.Home)) voices.Add((Speakers.Grandma, "Come taste this, " + Story.Name + "."));
            if (State.Kept(MemoryId.Shore)) voices.Add((Speakers.Water, "Carry it. It was always yours."));
            if (State.Kept(MemoryId.Mirror)) voices.Add((Speakers.Zora, "I'm right here. Keep walking."));
            foreach (var v in voices)
            {
                yield return Wait(1.1f);
                yield return Say(v.Item1, v.Item2);
            }
            yield return Tween.Until(() => Near(exitThreshold, 1.8f));
            Player.SetControl(false, false);
            Color dawn = UI.Hex("FFF1DC");
            yield return G.Fader.FadeTo(dawn, 1f, 3.2f);
            G.Narrator.Clear();
            Hud.SetVisible(false);

            var cards = G.Cards;
            Color ink = UI.Hex("2A1A10"), soft = UI.Hex("6B4A33");
            cards.ShowInstant(dawn);
            G.Fader.Set(dawn, 0f);
            yield return Tween.Wait(1.4f, true);
            yield return cards.Line("They offered me the future on one condition:", 36f, soft, FontKind.SansItalic, 0f, 1.6f, 1.6f);
            yield return cards.Line("arrive empty.", 36f, soft, FontKind.SansItalic, 6f, 1.6f, 2.4f);
            yield return cards.Line("I am going anyway.", 52f, ink, FontKind.Sans, 54f, 1.8f, 2.2f);
            int kept = State.KeptCount;
            yield return cards.Line(kept == GameState.MemoryCount ? "I am bringing everyone." : "I am bringing everyone I could carry.", 52f, ink, FontKind.Sans, 10f, 1.8f, 3.4f);
            yield return cards.ClearLines(1.6f);

            // What she carries out, in her own words.
            var carried = new List<string>();
            if (State.Kept(MemoryId.Porch)) carried.Add("my mother's hands");
            if (State.Kept(MemoryId.Home)) carried.Add("the kitchen");
            if (State.Kept(MemoryId.Shore)) carried.Add("the water");
            if (State.Kept(MemoryId.Mirror)) carried.Add("myself");
            yield return cards.Line("INSTALLATION FAILED", 16f, UI.Hex("B5522D"), FontKind.MonoBold, 0f, 1f, 0.6f, 10f);
            yield return cards.Line("Retained: " + kept + " of 4", 26f, ink, FontKind.Mono, 22f, 1f, 0.8f);
            yield return cards.Line(string.Join("  ·  ", carried), 30f, soft, FontKind.SansItalic, 16f, 1.4f, 1.2f);
            if (kept < GameState.MemoryCount)
                yield return cards.Line("What they took, I am going back for.", 26f, soft, FontKind.SansItalic, 30f, 1.4f, 1.2f);
            yield return cards.Line("Release eligibility: " + State.Standing + "%  —  " + GameState.StandingLabel(State.Standing), 20f, UI.Hex("B5522D"), FontKind.Mono, 34f, 1f, 4f);
            yield return cards.ClearLines(1.6f);
            yield return Closing();
        }

        static IEnumerator Dim(Light l, float factor, float seconds)
        {
            float from = l.intensity;
            yield return Tween.Run(seconds, k => l.intensity = Mathf.Lerp(from, from * factor, k));
        }

        /// <summary>The question the game is asking, the credits, and back to the title.</summary>
        IEnumerator Closing()
        {
            var cards = G.Cards;
            yield return cards.Recolor(Color.black, 2.2f);
            Audio.Ambience(null, 3f);
            yield return Tween.Wait(0.8f, true);
            yield return cards.Line("Can a utopian future that requires forgetting Black history", 34f, UI.C.Paper, FontKind.SansItalic, 0f, 2.2f, 0.4f);
            yield return cards.Line("be a future at all?", 34f, UI.C.Paper, FontKind.SansItalic, 6f, 2.2f, 5.5f);
            yield return cards.ClearLines(1.8f);

            yield return cards.Line("CLEAN INSTALL", 70f, UI.C.White, FontKind.Sans, 0f, 1.6f, 0.6f, 12f);
            var credits = cards.Add(Menus.CreditsText(), 20f, UI.C.Paper.A(0.9f), FontKind.Sans, 44f);
            credits.lineSpacing = 8f;
            yield return cards.Reveal(credits, 1.6f);
            yield return Tween.Wait(2.5f, true);
            var prompt = cards.Add("Press any key", 15f, UI.C.Mist.A(0.7f), FontKind.Mono, 50f, TextAlignmentOptions.Center, 8f);
            yield return cards.Reveal(prompt, 1f);
            float waited = 0f;
            while (waited < 90f && !AnyKey())
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }

            State.finished = true;
            GameState.DeleteSave();
            G.Fader.Set(Color.black, 1f);
            yield return cards.Hide(1.2f);
            G.QuitToTitle();
        }

        bool AnyKey()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var pad = UnityEngine.InputSystem.Gamepad.current;
            return (kb != null && kb.anyKey.wasPressedThisFrame)
                || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        }

        // ------------------------------------------------------------------ development
        /// <summary>Automated playthroughs: finish the intake puzzle immediately.</summary>
        public void DevFinishIntake(bool solve) => intakePuzzle.DevFinish(solve);
    }
}
