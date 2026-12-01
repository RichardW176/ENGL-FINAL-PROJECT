using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace CleanInstall
{
    /// <summary>
    /// The persistent heart of the game. Creates itself before the first scene loads (so any scene can be
    /// played directly from the Editor), owns the long-lived systems, and moves the player through the stages.
    /// </summary>
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }

        /// <summary>Development: skip the boot text and the wake-up conversation.</summary>
        public static bool DevFast;

        public GameState State { get; private set; } = new GameState();
        public GameSettings Settings { get; private set; }
        public GameInput Input { get; private set; }
        public AudioManager Audio { get; private set; }
        public Narrator Narrator { get; private set; }
        public Hud Hud { get; private set; }
        public Menus Menus { get; private set; }
        public ScreenFader Fader { get; private set; }
        public UIFx Fx { get; private set; }
        public PostFx Post { get; private set; }
        public PortraitRig Portrait { get; private set; }
        public TextCards Cards { get; private set; }

        public PlayerController Player { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public LevelBase Level { get; private set; }

        public bool Paused { get; private set; }
        public bool Transitioning { get; private set; }
        public bool AtTitle { get; private set; }

        /// <summary>On-screen puzzles set this to free the cursor.</summary>
        public bool UiMode { get; set; }

        /// <summary>True while the player may act in the world (not paused, not mid-transition, no menu open).</summary>
        public bool PlayerActive => !Paused && !Transitioning && !AtTitle && Player != null && (Menus == null || !Menus.AnyOpen);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("Game");
            DontDestroyOnLoad(go);
            go.AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            Settings = GameSettings.Load();
            Input = new GameInput();

            Audio = Child<AudioManager>("Audio");
            Narrator = Child<Narrator>("Narrator");

            var es = new GameObject("EventSystem");
            es.transform.SetParent(transform, false);
            es.AddComponent<EventSystem>();
            var module = es.AddComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null) module.AssignDefaultActions();

            var ui = new GameObject("UI").transform;
            ui.SetParent(transform, false);
            Fader = Child<ScreenFader>("Fader Logic");
            Fader.Build(ui);
            Fader.Set(Color.black, 1f);
            Hud = Child<Hud>("Hud Logic");
            Hud.Build(ui);
            Fx = Child<UIFx>("Glitch Logic");
            Fx.Build(ui);
            Menus = Child<Menus>("Menus Logic");
            Menus.Build(ui);
            Cards = Child<TextCards>("Cards Logic");
            Cards.Build(ui);

            Post = Child<PostFx>("PostFx");
            Post.Build();
            Portrait = Child<PortraitRig>("Portrait Rig");
            Portrait.Build();
            Hud.Profile.SetTexture(Portrait.Texture);

            Settings.Apply();
        }

        T Child<T>(string childName) where T : Component
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            return go.AddComponent<T>();
        }

        IEnumerator Start()
        {
            yield return null;
            BindScene();
            string scene = SceneManager.GetActiveScene().name;
            if (Level == null)
            {
                // A scene without a level (an empty test scene): just reveal it.
                Fader.Set(Color.black, 0f);
                yield break;
            }
            if (scene == "Facility")
            {
                yield return TitleRoutine(false);
            }
            else
            {
                // Pressed Play in a memory scene: start it directly with a plausible state.
                State = new GameState { appearanceStandardized = true };
                State.Set(MemoryId.Porch, MemoryStatus.Kept);
                Stage stage = scene == "Home" ? Stage.Home : scene == "Shore" ? Stage.Shore : Stage.Mirror;
                if (stage > Stage.Home) State.Set(MemoryId.Home, MemoryStatus.Kept);
                if (stage > Stage.Shore) State.Set(MemoryId.Shore, MemoryStatus.Kept);
                State.nameKnown = State.Kept(MemoryId.Home);
                State.Stage = stage;
                BeginLevel(stage);
            }
        }

        void BindScene()
        {
            Player = FindFirstObjectByType<PlayerController>();
            Interactor = Player != null ? Player.GetComponent<PlayerInteractor>() : null;
            Level = FindFirstObjectByType<LevelBase>();
            RefreshAppearance(false);
            Hud.Profile.Refresh(State, false);
        }

        // ------------------------------------------------------------------ flow
        public static string SceneFor(Stage stage) => stage switch
        {
            Stage.Home => "Home",
            Stage.Shore => "Shore",
            Stage.Mirror => "Mirror",
            _ => "Facility",
        };

        public void NewGame()
        {
            GameState.DeleteSave();
            State = new GameState();
            StartCoroutine(EnterStage(Stage.Intake, Color.black, 0.9f));
        }

        public void Continue()
        {
            State = GameState.Load() ?? new GameState();
            StartCoroutine(EnterStage(State.Stage, Color.black, 0.9f));
        }

        /// <summary>Move on to a stage that lives in another scene (or reload the current one).</summary>
        public void GoTo(Stage stage, Color cover, float fadeOut = 1.1f)
        {
            if (Transitioning) return;
            StartCoroutine(EnterStage(stage, cover, fadeOut));
        }

        /// <summary>Start the current stage over from its last save.</summary>
        public void RestartStage()
        {
            if (Transitioning) return;
            var saved = GameState.Load();
            if (saved != null) State = saved;
            StartCoroutine(EnterStage(State.Stage, Color.black, 0.6f));
        }

        /// <summary>Advance the stage inside the same scene (walking out of intake into the hall) and save.</summary>
        public void SetStage(Stage stage)
        {
            State.Stage = stage;
            State.Save();
        }

        public void QuitToTitle()
        {
            if (Transitioning) return;
            StartCoroutine(TitleRoutine(true));
        }

        IEnumerator EnterStage(Stage stage, Color cover, float fadeOut)
        {
            Transitioning = true;
            if (Fader.Alpha < 0.99f) yield return Fader.FadeTo(cover, 1f, fadeOut);
            else Fader.Set(cover, 1f);
            Cleanup();
            AtTitle = false;
            State.Stage = stage;
            State.Save();
            yield return LoadScene(SceneFor(stage));
            BindScene();
            BeginLevel(stage);
        }

        void BeginLevel(Stage stage)
        {
            AtTitle = false;
            Hud.SetVisible(true, true);
            Hud.Profile.SetVisibleInstant(stage != Stage.Intake);
            Level.Prepare(stage);
            Transitioning = false;
            Level.StartCoroutine(RunLevel(stage));
        }

        IEnumerator RunLevel(Stage stage)
        {
            yield return Level.Intro(stage);
            yield return Level.Run(stage);
        }

        IEnumerator TitleRoutine(bool fadeOut)
        {
            Transitioning = true;
            if (fadeOut) yield return Fader.FadeTo(Color.black, 1f, 0.7f);
            else Fader.Set(Color.black, 1f);
            Cleanup();
            if (fadeOut || SceneManager.GetActiveScene().name != "Facility")
            {
                yield return LoadScene("Facility");
                BindScene();
            }
            AtTitle = true;
            Hud.SetVisible(false, true);
            Hud.Profile.SetVisibleInstant(false);
            if (Level != null) Level.PrepareTitle();
            Audio.Music("mus_facility", 3f, 0.9f);
            Audio.Ambience("amb_facility", 3f);
            Menus.ShowTitle();
            Transitioning = false;
            yield return Fader.FadeTo(Color.black, 0f, 1.8f);
        }

        IEnumerator LoadScene(string sceneName)
        {
            var op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError("Scene '" + sceneName + "' is not in the build list.");
                yield break;
            }
            while (!op.isDone) yield return null;
            yield return null;
        }

        void Cleanup()
        {
            Narrator.Clear();
            Narrator.AllowSkip = true;
            Hud.ResetTransient();
            Menus.CloseAll();
            Fx.SetContinuous(0f);
            Post.ResetAll();
            UiMode = false;
            Paused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Audio.Duck(1f);
        }

        // ------------------------------------------------------------------ memories
        /// <summary>Records the outcome of a memory, and lets the interface and her profile react.</summary>
        public void ResolveMemory(MemoryId id, bool kept, float integrity = 1f)
        {
            State.Set(id, kept ? MemoryStatus.Kept : MemoryStatus.Lost, integrity);
            Hud.Profile.Refresh(State, true);
            RefreshAppearance(true);
            if (kept)
            {
                Audio.Sfx("memory_kept", 0.9f);
                Hud.Toast(ToastKind.Kept, "MEMORY RETAINED  ·  " + Memories.Title(id),
                    "Release eligibility −" + GameState.StandingPerMemory + "%  →  " + State.Standing + "%", 6f);
                StartCoroutine(After(1.8f, () => Audio.Sfx("standing_down", 0.7f)));
            }
            else
            {
                Audio.Sfx("memory_lost", 0.9f);
                Hud.Toast(ToastKind.Lost, "MEMORY CLEANED  ·  " + Memories.Title(id),
                    "Profile corrected  ·  " + Memories.Correction(id), 6f);
                Hud.Profile.Scan(UI.C.Teal);
            }
        }

        /// <summary>Pushes the current appearance to every avatar that mirrors the player (her body, her portrait).</summary>
        public void RefreshAppearance(bool animate)
        {
            var look = State.Appearance;
            foreach (var avatar in AvatarAppearance.Tracking)
                if (avatar != null) avatar.Apply(look, animate);
        }

        public static IEnumerator After(float seconds, Action action)
        {
            yield return Tween.Wait(seconds);
            action();
        }

        // ------------------------------------------------------------------ pause + cursor
        public void SetPaused(bool paused)
        {
            if (Paused == paused || Transitioning || AtTitle) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;
            Audio.Duck(paused ? 0.4f : 1f);
            if (paused) Menus.ShowPause();
            else Menus.CloseAll();
        }

        void Update()
        {
            Input.Tick();

            if (!Transitioning)
            {
                bool back = Input.Pause.WasPressedThisFrame();
                if (Menus.AnyOpen)
                {
                    if (back || (Input.UsingGamepad && Input.Secondary.WasPressedThisFrame())) Menus.Back();
                }
                else if (back && !AtTitle)
                {
                    SetPaused(true);
                }
            }

            bool free = AtTitle || Paused || Menus.AnyOpen || UiMode;
            var wanted = free ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != wanted) Cursor.lockState = wanted;
            if (Cursor.visible != free) Cursor.visible = free;

            if (!Paused && !AtTitle && !Transitioning) State.playSeconds += Time.unscaledDeltaTime;
        }

        void OnApplicationQuit()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        // ------------------------------------------------------------------ development
        /// <summary>
        /// Jump straight to a stage with chosen outcomes. keptMask / lostMask are bit flags per memory
        /// (1 = Porch, 2 = Home, 4 = Shore, 8 = Mirror).
        /// </summary>
        public void DevJump(Stage stage, int keptMask = 0, int lostMask = 0)
        {
            State = new GameState { appearanceStandardized = stage > Stage.Intake };
            for (int i = 0; i < GameState.MemoryCount; i++)
            {
                if ((keptMask & (1 << i)) != 0) State.Set((MemoryId)i, MemoryStatus.Kept);
                else if ((lostMask & (1 << i)) != 0) State.Set((MemoryId)i, MemoryStatus.Lost);
            }
            State.nameKnown = State.Kept(MemoryId.Home) || State.Kept(MemoryId.Mirror);
            Transitioning = false;
            StartCoroutine(EnterStage(stage, Color.black, 0.3f));
        }
    }
}
