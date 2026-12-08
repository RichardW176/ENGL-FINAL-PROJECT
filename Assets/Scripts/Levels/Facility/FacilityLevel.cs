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

        /// <summary>
        /// What all the air is tinted to once the facility has lost its light (the refusal). The scene builder
        /// sets the air beyond the passage against this, so that it still comes out as morning.
        /// </summary>
        public static readonly Color DarkAir = new Color(0.5f, 0.53f, 0.6f);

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
        [Tooltip("The middle of the gate's opening, facing the way through it.")]
        public Transform gateThreshold;
        public SlidingDoor hiddenExit;
        public GameObject exitPassage;
        public Transform exitEntrance;
        [Tooltip("The middle of the passage's far end, facing out into the light.")]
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
            // Coming back out of a memory, what she looks at first is chosen for her (HallAfter, Release), and that
            // starts before the white has cleared.
            else if (stage != Stage.HallToHome && !Game.DevFast)
            {
                BeginScripted();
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
            ClarityQueue("intake.console.go-ahead");
            yield return Tween.Until(() => used);
            intakeConsole.available = false;
            Hud.SetObjective(null);
            G.Narrator.Clear();

            // The puzzle
            G.Interactor.Locked = true;
            G.UiMode = true;
            G.Narrator.AllowSkip = false;
            yield return Player.EnterFocus(intakeConsoleView, 46f, 1f);
            ClarityQueue("intake.console.in-pieces");
            ClarityQueue("intake.console.auto-fix");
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
                    yield return Clarity("intake.kept.oh");
                    yield return Clarity("intake.kept.back-together");
                }
                else
                {
                    yield return Clarity("intake.kept.removed");
                    yield return Clarity("intake.kept.enough");
                }
                yield return Clarity("intake.kept.permitted");
                yield return Clarity("intake.kept.note-it");
                yield return Clarity("intake.kept.no-room");
            }
            else
            {
                yield return Clarity("intake.lost.lighter");
                yield return Clarity("intake.lost.perfect");
                yield return Clarity("intake.lost.how-it-works");
            }
            ClarityQueue("intake.continue");
            intakeDoor.SetOpen(true);
            G.SetStage(Stage.HallToHome);
        }

        /// <summary>Waking up: look, walk, the mirror, and the first correction.</summary>
        IEnumerator IntakeWake()
        {
            Player.SetControl(false, true);
            yield return Wait(0.5f);
            yield return Clarity("intake.wake.good-morning");
            yield return Clarity("intake.wake.asleep");
            Hud.ShowHint("look", G.Input.LookGlyph, "Look around");
            float a0 = Player.AngleLooked;
            yield return Tween.Until(() => Player.AngleLooked - a0 > 70f, 9f);
            Hud.HideHint("look");
            yield return Clarity("intake.wake.name");
            yield return Clarity("intake.wake.reserved");

            Player.SetControl(true, true);
            Hud.ShowHint("move", G.Input.MoveGlyph, "Move");
            float d0 = Player.DistanceWalked;
            yield return Tween.Until(() => Player.DistanceWalked - d0 > 1.2f, 14f);
            Hud.HideHint("move");
            yield return Clarity("intake.wake.motor");
            yield return Clarity("intake.wake.mirror");
            Hud.SetObjective("Look in the mirror");
            yield return Tween.Until(() => Near(mirrorPoint, 1.8f) && Facing(mirrorLook.position, 42f));
            Hud.SetObjective(null);

            Audio.Sfx("ui_confirm", 0.7f);
            Hud.Profile.Show();
            yield return Clarity("intake.mirror.there-you-are");
            yield return Clarity("intake.mirror.profile");
            yield return Wait(0.9f);
            yield return Clarity("intake.mirror.standardize");

            // The first correction happens to her without asking.
            State.appearanceStandardized = true;
            G.RefreshAppearance(true);
            Hud.Profile.Scan(UI.C.Teal);
            Audio.Sfx("correction", 0.9f);
            G.Post.Glitch(0.45f, 0.5f);
            G.Fx.Flash(UI.C.Teal, 0.14f, 0.6f);
            Hud.Toast(ToastKind.Lost, "APPEARANCE STANDARDIZED", "Profile corrected  ·  hair: default", 5f);
            yield return Wait(2.6f);
            yield return Clarity("intake.mirror.simpler");
            yield return Clarity("intake.mirror.inside");
            yield return Clarity("intake.mirror.corrupted");
        }

        IEnumerator IntakeNudges()
        {
            yield return Tween.Until(() => intakePuzzle.TimeLeft < 42f && intakePuzzle.TimeLeft > 0f);
            ClarityQueue("intake.console.let-go");
            yield return Tween.Until(() => intakePuzzle.TimeLeft < 14f);
            ClarityQueue("intake.console.shortly");
        }

        IEnumerator HallToHome()
        {
            var door = doors[0];
            bool entered = false;
            door.interactable.onInteract = _ => entered = true;
            Hud.SetObjective("Continue down the hall");
            if (Game.DevFast) door.SetState(MemoryDoorState.Ready);
            else yield return HallTour(door);
            Hud.SetObjective("Enter the memory: HOME");
            yield return Tween.Until(() => entered);
            yield return EnterMemory(door, Stage.Home);
        }

        /// <summary>
        /// Her first steps into the hall are not her own. She is walked to the middle of it and shown three things
        /// in turn, held on each for as long as Clarity talks about it: the city outside, the far end of the hall,
        /// and the first door. Only then does she get her hands back, and the door will open.
        /// </summary>
        IEnumerator HallTour(MemoryDoor door)
        {
            yield return Tween.Until(() => Player.transform.position.z > hallStart.position.z);
            BeginScripted();
            Hud.SetObjective(null);   // there is nothing for her to do until it is over
            // the middle of the hall, level with the middle of the first window
            Vector3 centre = new Vector3(hallStart.position.x, Player.transform.position.y, windowPoint.position.z);

            // 1. The city, out of the window: straight out and a little up, so the glass fills the view.
            var walk = StartCoroutine(Player.WalkTo(centre));
            yield return LookAt(centre + new Vector3(70f, Player.eyeHeight + 8f, 0f), 2f);
            yield return walk;
            yield return G.Narrator.WaitUntilQuiet();
            yield return Clarity("home.hall.window");

            // 2. The far end of the hall, where the gate is. She is already being turned as Clarity says "this way".
            Player.HoldLookOn(gateThreshold.position + Vector3.up * 2.1f, 2f);
            yield return Clarity("home.hall.this-way");
            yield return Clarity("home.hall.far-end");
            if (State.Kept(MemoryId.Porch)) yield return Clarity("home.hall.designation");

            // 3. The first door.
            yield return ShowDoor(door, "home.door.first-file", "home.door.step-inside");
            EndScripted();
        }

        /// <summary>The middle of the hall, level with a point along it.</summary>
        Vector3 HallCentre(float z) => new Vector3(hallStart.position.x, Player.transform.position.y, z);

        /// <summary>The camera is turned to a door, which lights up, and held there while Clarity says what is behind it.</summary>
        IEnumerator ShowDoor(MemoryDoor door, params string[] lines)
        {
            door.SetState(MemoryDoorState.Ready);
            yield return LookAt(door.transform.position + Vector3.up * 1.45f, 1.7f);
            foreach (var line in lines) yield return Clarity(line);
        }

        /// <summary>
        /// Coming back out of a memory. She is held on whatever Clarity's reaction is about, let go to walk on, and
        /// stopped again short of the next door to be shown it. Only after that will the door open.
        /// </summary>
        IEnumerator HallAfter(int finishedDoor, Stage nextStage)
        {
            var next = doors[finishedDoor + 1];
            bool entered = false;
            next.interactable.onInteract = _ => entered = true;
            yield return Wait(0.7f);
            partitions[finishedDoor].SetOpen(true);
            if (Game.DevFast)
            {
                next.SetState(MemoryDoorState.Ready);
            }
            else
            {
                // (Prepare has already taken the controls)
                yield return finishedDoor == 0 ? AfterHome() : AfterShore();
                EndScripted();
                Hud.SetObjective("Continue to the next memory");

                // Two metres short of the middle of the hall in front of the door, which is where she is walked to.
                float doorZ = next.transform.position.z;
                yield return Tween.Until(() => Player.transform.position.z > doorZ - 7f);
                BeginScripted();
                Hud.SetObjective(null);
                var walk = StartCoroutine(Player.WalkTo(HallCentre(doorZ - 5f)));
                yield return finishedDoor == 0
                    ? ShowDoor(next, "shore.door.no-source", "shore.door.ocean", "shore.door.tide")
                    : ShowDoor(next, "mirror.door.last-file", "mirror.door.check");
                yield return walk;
                EndScripted();
            }
            Hud.SetObjective(finishedDoor == 0 ? "Enter the memory: THE SHORE" : "Enter the memory: THE MIRROR");
            yield return Tween.Until(() => entered);
            yield return EnterMemory(next, nextStage);
        }

        /// <summary>
        /// Out of Home. She comes out facing the screen across the hall and is kept on it: whichever way it went,
        /// what Clarity says is about the number and the face it shows.
        /// </summary>
        IEnumerator AfterHome()
        {
            yield return LookAt(displays[0].transform.position, 1.2f);
            yield return Wait(0.5f);
            if (State.Kept(MemoryId.Home))
            {
                yield return Clarity("shore.hall.standards");
                yield return Clarity("shore.hall.review");
            }
            else
            {
                yield return Clarity("shore.hall.beautifully");
                yield return Clarity("shore.hall.easier");
            }
        }

        /// <summary>
        /// Out of the Shore. If she is keeping things, Clarity talks about her number, and she is held on the screen
        /// that shows it. Otherwise she is "nearly there", and is turned to look at where.
        /// </summary>
        IEnumerator AfterShore()
        {
            int keptCount = State.KeptCount;
            if (keptCount >= 2)
            {
                yield return LookAt(displays[1].transform.position, 1.2f);
                yield return Wait(0.5f);
                yield return Clarity("mirror.hall.direct");
                yield return Clarity("mirror.hall.set-down");
            }
            else
            {
                var walk = StartCoroutine(Player.WalkTo(HallCentre(doors[1].transform.position.z)));
                yield return LookAt(gateThreshold.position + Vector3.up * 2.1f, 1.8f);
                yield return walk;
                yield return Clarity(keptCount == 1 ? "mirror.hall.one-thing" : "mirror.hall.becoming");
            }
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
            if (!Game.DevFast)
            {
                // (Prepare has already taken the controls)
                yield return ReleaseTour();
                EndScripted();
            }
            bool used = false;
            terminal.available = true;
            terminal.onInteract = _ => used = true;
            Hud.SetObjective("Use the release terminal");
            yield return Tween.Until(() => used);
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

        /// <summary>
        /// Out of the last memory. If her shadow came out with her she is turned back to the door they came through.
        /// If she kept nothing she is shown herself on the screen. Either way she ends up in the middle of the hall,
        /// held on the release form at the end of it, and only then is it hers to walk to.
        /// </summary>
        IEnumerator ReleaseTour()
        {
            yield return Wait(0.5f);
            int kept = State.KeptCount;
            if (State.Kept(MemoryId.Mirror))
            {
                yield return LookAt(doors[2].transform.position + Vector3.up * 1.45f, 1.8f);
                yield return Clarity("release.hall.with-her");
            }
            if (kept == 0)
            {
                yield return LookAt(displays[2].transform.position, 1.2f);
                yield return Clarity("release.hall.everything");
            }
            var walk = StartCoroutine(Player.WalkTo(HallCentre(doors[2].transform.position.z)));
            yield return LookAt(terminal.transform.position + Vector3.up * 1.5f, 1.8f);
            yield return walk;
            if (kept == 0)
            {
                yield return Clarity("release.hall.one-step");
            }
            else
            {
                yield return Clarity("release.hall.reviewed");
                yield return Clarity("release.hall.kept-count", ("count", kept == 1 ? "one item" : kept + " items"));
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
            ClarityQueue("release.clean.gate");
            ClarityQueue("release.clean.fit");
            // Nothing stops her at the gate. She walks on into the light, and it is the light that takes the screen.
            yield return Tween.Until(() => Through(gateThreshold, 4f));
            Hud.SetObjective(null);
            yield return G.Fader.FadeTo(Color.white, 1f, 2.8f);
            Player.SetControl(false, false);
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
            // "Welcome to the future" is the sentence Womack's chapter ends on (p. 24), where it is an invitation. The
            // fit is the one-size-fits-all answer Alaoui describes, with whiteness as the default setting (pp. 202, 204).
            yield return cards.Line("Welcome to the future, " + Story.Designation + ".", 30f, ink, FontKind.Sans, 46f, 1.3f, 1.5f);
            yield return cards.Line("You fit perfectly.", 30f, ink, FontKind.Sans, 8f, 1.3f, 3f);
            yield return cards.ClearLines(1.4f);
            yield return Tween.Wait(0.8f, true);
            // What is left of the first memory.
            yield return cards.Line(Narrator.Format(IntakePuzzle.Remainder), 34f, soft, FontKind.SansItalic, 0f, 2f, 4f);
            yield return cards.ClearLines(1.6f);
            // The last sentence of Bell's "The Space Traders" (p. 354), turned toward her: there, twenty million
            // people are stripped, lined up and led into the ships, leaving the New World the way their forebears came.
            yield return cards.Line("She arrived in the future the way her people arrived in the New World:", 30f, soft, FontKind.SansItalic, 0f, 1.8f, 1.2f);
            yield return cards.Line("stripped, counted, and carrying nothing.", 30f, ink, FontKind.SansItalic, 6f, 1.8f, 4f);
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
            if (air != null) air.FadeTint(DarkAir, 1.8f);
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
            G.Post.SetVignette(0f, 5f);   // and the dark at the edges lets go as she walks toward the morning
            Audio.Music("mus_exit", 5f);
            Hud.Profile.Hide();
            // One voice for each memory she kept, each from the reading that memory retells: the girl who went out as
            // a space princess (Womack, pp. 5-6); the pot, and her name; Drexciya's James Stinson, who says the rest
            // of the story is told once the storm is over, and the journey home on their map (Gaskins, pp. 71, 74);
            // and what Red wanted in Us, both of them above ground (Musser, p. 25).
            var voices = new List<(Speaker, string)>();
            if (State.Kept(MemoryId.Porch)) voices.Add((Speakers.Mama, "There she goes. My girl from outer space."));
            if (State.Kept(MemoryId.Home)) voices.Add((Speakers.Grandma, ClarityScript.Line("home.family.come-taste", ("name", Story.Name))));
            if (State.Kept(MemoryId.Shore)) voices.Add((Speakers.Water, "When the storm is over, we tell the rest. Go on home."));
            if (State.Kept(MemoryId.Mirror)) voices.Add((Speakers.Zora, "Both of us, up here. Keep walking."));
            // The ones she kept go out with her. They do not hold her at the door: she can be in the light before
            // they have finished, and they finish there.
            bool spoken = voices.Count == 0;
            if (!spoken) StartCoroutine(Voices(voices, () => spoken = true));

            // The passage has no end wall, only morning, and room to keep walking into it.
            yield return Tween.Until(() => spoken && Through(exitThreshold, 4f));
            Color dawn = UI.Hex("FFF1DC");
            yield return G.Fader.FadeTo(dawn, 1f, 3.2f);   // still walking
            Player.SetControl(false, false);
            G.Narrator.Clear();
            Hud.SetVisible(false);

            var cards = G.Cards;
            Color ink = UI.Hex("2A1A10"), soft = UI.Hex("6B4A33");
            cards.ShowInstant(dawn);
            G.Fader.Set(dawn, 0f);
            yield return Tween.Wait(1.4f, true);
            // The offer is the Trade in Bell's "The Space Traders": a golden future for the country, on the condition
            // that its Black citizens are handed over with nothing (pp. 326-354). Her answer turns the Reverend
            // Jasper's (p. 341): his people were carried here and he will only leave carried; she leaves walking. What
            // she brings is what the narrator of Howze's "Bludgeon" hopes to be allowed to take home, his memories
            // (p. 45), and a future tied to the past without being held down by it (Nelson, p. 8).
            yield return cards.Line("They offered me the future on one condition:", 36f, soft, FontKind.SansItalic, 0f, 1.6f, 1.6f);
            yield return cards.Line("arrive empty.", 36f, soft, FontKind.SansItalic, 6f, 1.6f, 2.4f);
            yield return cards.Line("I am going anyway. On my own feet.", 52f, ink, FontKind.Sans, 54f, 1.8f, 2.2f);
            int kept = State.KeptCount;
            yield return cards.Line(kept == GameState.MemoryCount ? "I am bringing everyone." : "I am bringing everyone I could carry.", 52f, ink, FontKind.Sans, 10f, 1.8f, 3.4f);
            yield return cards.ClearLines(1.6f);

            // What she carries out, in her own words.
            var carried = new List<string>();
            if (State.Kept(MemoryId.Porch)) carried.Add("the space princess");
            if (State.Kept(MemoryId.Home)) carried.Add("the kitchen");
            if (State.Kept(MemoryId.Shore)) carried.Add("the country underwater");
            if (State.Kept(MemoryId.Mirror)) carried.Add("my shadow");
            yield return cards.Line("INSTALLATION FAILED", 16f, UI.Hex("B5522D"), FontKind.MonoBold, 0f, 1f, 0.6f, 10f);
            yield return cards.Line("Retained: " + kept + " of 4", 26f, ink, FontKind.Mono, 22f, 1f, 0.8f);
            yield return cards.Line(string.Join("  ·  ", carried), 30f, soft, FontKind.SansItalic, 16f, 1.4f, 1.2f);
            // PaPa LaBas, on finding the Text destroyed: they will make their own (Reed, in Nelson, p. 7).
            if (kept < GameState.MemoryCount)
                yield return cards.Line("What they erased, I will write again.", 26f, soft, FontKind.SansItalic, 30f, 1.4f, 1.2f);
            yield return cards.Line("Release eligibility: " + State.Standing + "%  —  " + GameState.StandingLabel(State.Standing), 20f, UI.Hex("B5522D"), FontKind.Mono, 34f, 1f, 4f);
            yield return cards.ClearLines(1.6f);
            yield return Closing();
        }

        IEnumerator Voices(List<(Speaker, string)> lines, System.Action done)
        {
            foreach (var v in lines)
            {
                yield return Wait(0.8f);
                yield return Say(v.Item1, v.Item2);
            }
            done();
        }

        /// <summary>
        /// True once she has gone through an opening and <paramref name="depth"/> metres on from it, in any
        /// direction. The opening is a point in the middle of it, facing the way through.
        /// </summary>
        bool Through(Transform opening, float depth)
        {
            if (opening == null || Player == null) return false;
            Vector3 p = opening.InverseTransformPoint(Player.transform.position);
            p.y = 0f;
            return p.z > 0f && p.sqrMagnitude > depth * depth;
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
