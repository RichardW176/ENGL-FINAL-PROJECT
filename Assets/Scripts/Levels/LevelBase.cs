using System.Collections;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// One per scene. Holds the scene's references and runs its script as a coroutine.
    /// <see cref="Game"/> calls <see cref="Prepare"/> while the screen is still covered, then <see cref="Intro"/>
    /// (the fade-in) and <see cref="Run"/> (the level itself).
    /// </summary>
    public abstract class LevelBase : MonoBehaviour
    {
        [Header("Level")]
        public Transform spawn;
        public string music = "";
        public string ambience = "";
        [Tooltip("hard, wood or sand")]
        public string surface = "hard";

        protected Game G => Game.I;
        protected PlayerController Player => Game.I.Player;
        protected Hud Hud => Game.I.Hud;
        protected AudioManager Audio => Game.I.Audio;
        protected GameState State => Game.I.State;

        /// <summary>Synchronous setup: place the player, set object states. The screen is covered.</summary>
        public virtual void Prepare(Stage stage)
        {
            if (spawn != null) Player.Teleport(spawn);
            Player.surface = surface;
            Player.SetControl(true, true);
            Audio.Music(string.IsNullOrEmpty(music) ? null : music, 2.5f);
            Audio.Ambience(string.IsNullOrEmpty(ambience) ? null : ambience, 2.5f);
            Audio.Layer(null, 0f, 1.5f);
        }

        /// <summary>How the scene is revealed. Default: fade up from whatever colour covers the screen.</summary>
        public virtual IEnumerator Intro(Stage stage)
        {
            yield return G.Fader.FadeTo(Color.black, 0f, 1.4f);
        }

        /// <summary>The level's script.</summary>
        public abstract IEnumerator Run(Stage stage);

        /// <summary>Shown as the title menu's backdrop; only the facility implements it.</summary>
        public virtual void PrepareTitle() { }

        // ------------------------------------------------------------------ script helpers
        protected IEnumerator Say(Speaker speaker, string text, float hold = -1f) => G.Narrator.Say(speaker, text, hold);
        /// <summary>Clarity says a line from her script (<see cref="ClarityScript"/>), and the level waits for it.</summary>
        protected IEnumerator Clarity(string line, params (string key, string value)[] fill) => G.Narrator.Say(Speakers.Clarity, ClarityScript.Line(line, fill));
        /// <summary>Clarity says a line from her script while the level carries on.</summary>
        protected void ClarityQueue(string line) => G.Narrator.Queue(Speakers.Clarity, ClarityScript.Line(line));
        protected void Queue(Speaker speaker, string text) => G.Narrator.Queue(speaker, text);
        protected static IEnumerator Wait(float seconds) => Tween.Wait(seconds);

        protected bool Near(Transform point, float radius)
        {
            if (point == null || Player == null) return false;
            Vector3 d = Player.transform.position - point.position;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        protected IEnumerator UntilNear(Transform point, float radius) => Tween.Until(() => Near(point, radius));

        /// <summary>True when the player is looking roughly toward a point.</summary>
        protected bool Facing(Vector3 worldPoint, float degrees = 30f)
        {
            var cam = Player.cam.transform;
            return Vector3.Angle(cam.forward, worldPoint - cam.position) <= degrees;
        }

        // ------------------------------------------------------------------ scripted beats
        // A stretch in which the level has her: between BeginScripted and EndScripted she cannot walk, look or
        // use anything, and the camera is put where the script wants it and held there for as long as each step
        // lasts.
        //
        //     BeginScripted();
        //     yield return LookAt(thing.position);     // the camera turns to it, and stays
        //     yield return Clarity("some.line");       // ...for as long as this takes
        //     yield return LookAt(nextThing.position);
        //     yield return Clarity("another.line");
        //     EndScripted();                           // she has her hands back

        /// <summary>Takes walking, looking and interaction away from the player.</summary>
        protected void BeginScripted()
        {
            Player.SetControl(false, false);
            G.Interactor.Locked = true;
        }

        /// <summary>Turns the camera to a point and holds it there. Waits until the camera has arrived.</summary>
        protected IEnumerator LookAt(Vector3 worldPoint, float seconds = 1.4f) => Player.LookAt(worldPoint, seconds);

        /// <summary>Lets go of the camera and gives everything back.</summary>
        protected void EndScripted()
        {
            Player.ReleaseLook();
            Player.SetControl(true, true);
            G.Interactor.Locked = false;
        }

        /// <summary>Standard title card for a memory level.</summary>
        protected IEnumerator MemoryCard(MemoryId id)
        {
            yield return Hud.TitleCard(Memories.Index(id), Memories.Title(id), Memories.Flag(id));
        }
    }
}
