using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Speaks lines as typed subtitles, one at a time. Level scripts either wait on a line
    /// (<c>yield return Say(...)</c>) or queue it and carry on. The player keeps control while lines play.
    /// Markup: wrap a word in [[double brackets]] to have the facility redact it.
    /// </summary>
    public class Narrator : MonoBehaviour
    {
        class Line
        {
            public Speaker speaker;
            public string text;
            public float hold;
            public bool done;
        }

        static readonly Regex Redaction = new Regex(@"\[\[(.+?)\]\]", RegexOptions.Compiled);

        readonly Queue<Line> queue = new Queue<Line>();
        Line current;
        Coroutine runner;

        /// <summary>Set false while an on-screen puzzle is using the same keys (Space/Enter).</summary>
        public bool AllowSkip { get; set; } = true;

        public bool Busy => current != null || queue.Count > 0;

        /// <summary>Converts [[word]] into a solid bar: the facility has removed it "for your comfort".</summary>
        public static string Format(string text)
        {
            string bar = UI.Tag(UI.C.TealDeep);
            return Redaction.Replace(text, m => "<mark=" + bar + "FF><alpha=#00>" + m.Groups[1].Value + "<alpha=#FF></mark>");
        }

        /// <summary>The same text with the redaction markers removed (the word comes back).</summary>
        public static string Unredacted(string text) => Redaction.Replace(text, "$1");

        /// <summary>Queue a line and wait until it has been fully shown.</summary>
        public IEnumerator Say(Speaker speaker, string text, float hold = -1f)
        {
            var line = Enqueue(speaker, text, hold);
            while (!line.done) yield return null;
        }

        /// <summary>Queue a line without waiting for it.</summary>
        public void Queue(Speaker speaker, string text, float hold = -1f) => Enqueue(speaker, text, hold);

        Line Enqueue(Speaker speaker, string text, float hold)
        {
            var line = new Line { speaker = speaker, text = text, hold = hold };
            // A line with no words in it has been cut from the script: it is over before it starts.
            if (string.IsNullOrWhiteSpace(text)) { line.done = true; return line; }
            queue.Enqueue(line);
            if (runner == null) runner = StartCoroutine(Run());
            return line;
        }

        /// <summary>Drops everything, including the line on screen.</summary>
        public void Clear()
        {
            if (runner != null) StopCoroutine(runner);
            runner = null;
            if (current != null) current.done = true;
            current = null;
            foreach (var l in queue) l.done = true;
            queue.Clear();
            if (Game.I != null && Game.I.Hud != null) Game.I.Hud.HideLine();
        }

        /// <summary>Waits until nothing is being said.</summary>
        public IEnumerator WaitUntilQuiet()
        {
            while (Busy) yield return null;
        }

        bool SkipPressed => AllowSkip && Game.I.PlayerActive && Game.I.Input.Skip.WasPressedThisFrame();

        IEnumerator Run()
        {
            var hud = Game.I.Hud;
            while (queue.Count > 0)
            {
                current = queue.Dequeue();
                var line = current;
                int count = hud.ShowLine(line.speaker, Format(line.text));
                float speed = 46f * Game.I.Settings.textSpeed;
                float shown = 0f, pause = 0f;
                int revealed = 0;
                while (revealed < count)
                {
                    if (SkipPressed) { revealed = count; break; }
                    float dt = Time.deltaTime;
                    if (pause > 0f) { pause -= dt; yield return null; continue; }
                    shown += speed * dt;
                    int target = Mathf.Min(count, Mathf.FloorToInt(shown));
                    while (revealed < target)
                    {
                        char ch = hud.LineCharacter(revealed);
                        revealed++;
                        if (char.IsLetterOrDigit(ch) && revealed % 2 == 0) Game.I.Audio.Blip(line.speaker);
                        if (revealed < count - 1)
                        {
                            if (ch == ',' || ch == ';') pause = 0.09f;
                            else if (ch == '.' || ch == '?' || ch == '!' || ch == '—' || ch == '…') pause = 0.24f;
                            if (pause > 0f) { pause /= Game.I.Settings.textSpeed; shown = revealed; break; }
                        }
                    }
                    hud.SetLineProgress(revealed);
                    yield return null;
                }
                hud.SetLineProgress(count);
                yield return null;

                float hold = line.hold >= 0f ? line.hold : Mathf.Clamp(0.95f + 0.04f * count, 1.5f, 5.5f) / Mathf.Lerp(1f, Game.I.Settings.textSpeed, 0.5f);
                float t = 0f;
                while (t < hold)
                {
                    if (SkipPressed) break;
                    t += Time.deltaTime;
                    yield return null;
                }
                line.done = true;
                current = null;
                if (queue.Count == 0)
                {
                    hud.HideLine();
                    yield return Tween.Wait(0.18f);
                }
                else
                {
                    yield return Tween.Wait(0.12f);
                }
            }
            runner = null;
        }
    }
}
