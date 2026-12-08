using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Everything Clarity says, and every line of the other voices that is not retold from one of the readings (the
    /// family's cooking cues and asides, the water's replies, a few more). They are kept out of the code, in
    /// <c>Assets/Resources/Dialogue/Clarity.json</c>, so that they can be rewritten without touching a script: a
    /// level asks for a line by its id. Lines that retell a reading stay in the code, beside a note of their source.
    /// In the Editor the file is read from disk, and looked at again each time a line is asked for, so a line
    /// rewritten while the game is running is what she says the next time it comes up. The page in
    /// <c>Tools/ClarityEditor</c> edits the file. A build carries the file with it and reads it once.
    /// </summary>
    public static class ClarityScript
    {
        [Serializable] class Sheet { public Scene[] scenes; }
        [Serializable] class Scene { public Entry[] lines; }
        [Serializable] class Entry { public string id; public string text; }

        const string Resource = "Dialogue/Clarity";

        static Dictionary<string, string> lines;
        static readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>
        /// The words of a line. <paramref name="fill"/> gives what goes in place of each {key} in it. A line that
        /// has been emptied comes back empty, and the narrator passes over it.
        /// </summary>
        public static string Line(string id, params (string key, string value)[] fill)
        {
            Ready();
            if (!lines.TryGetValue(id, out string text))
            {
                if (warned.Add(id)) Debug.LogWarning("Clarity has no line called '" + id + "' in " + Resource + ".json.");
                return "";
            }
            if (fill != null)
                foreach (var (key, value) in fill) text = text.Replace("{" + key + "}", value);
            return text;
        }

        /// <summary>
        /// The words of a line, or <paramref name="fallback"/> if the script has no such line or it has been
        /// emptied. For text the game cannot leave out, such as a statement she has to stand on.
        /// </summary>
        public static string LineOr(string id, string fallback)
        {
            Ready();
            return lines.TryGetValue(id, out string text) && !string.IsNullOrWhiteSpace(text) ? text : fallback;
        }

        /// <summary>
        /// The id of a line in a numbered run ("release.thanks.1", ".2" and so on), counting from zero. Past the
        /// end of the run it is the last line again, however many the script has.
        /// </summary>
        public static string Step(string prefix, int index)
        {
            Ready();
            int count = 1;
            while (lines.ContainsKey(prefix + (count + 1))) count++;
            return prefix + Mathf.Clamp(index + 1, 1, count);
        }

        static void Ready()
        {
#if UNITY_EDITOR
            if (lines != null)
            {
                // Has the file been rewritten since it was read? Caught half written it will not read: she keeps
                // the lines she had, and the next line asked for tries again.
                var now = Stamp();
                if (now != stamp) { stamp = now; stale = true; }
                if (stale && Read(FromDisk())) stale = false;
                return;
            }
            stamp = Stamp();
            stale = false;
            if (Read(FromDisk())) return;
#else
            if (lines != null) return;
#endif
            var asset = Resources.Load<TextAsset>(Resource);
            if (asset != null && Read(asset.text)) return;
            lines = new Dictionary<string, string>();
            Debug.LogError("Clarity's script could not be read from " + Resource + ".json. She will say nothing.");
        }

#if UNITY_EDITOR
        static DateTime stamp;
        static bool stale;

        static string FilePath => Path.Combine(Application.dataPath, "Resources/" + Resource + ".json");

        static DateTime Stamp()
        {
            try { return File.GetLastWriteTimeUtc(FilePath); }
            catch (IOException) { return DateTime.MinValue; }
            catch (UnauthorizedAccessException) { return DateTime.MinValue; }
        }

        static string FromDisk()
        {
            try { return File.ReadAllText(FilePath); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
#endif

        /// <summary>Takes the lines from the script's text. False, with nothing changed, if it is not a script.</summary>
        static bool Read(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            Sheet sheet;
            try { sheet = JsonUtility.FromJson<Sheet>(json); }
            catch (ArgumentException) { return false; }
            if (sheet == null || sheet.scenes == null) return false;

            var table = new Dictionary<string, string>();
            foreach (var scene in sheet.scenes)
            {
                if (scene == null || scene.lines == null) continue;
                foreach (var entry in scene.lines)
                    if (entry != null && !string.IsNullOrEmpty(entry.id)) table[entry.id] = entry.text ?? "";
            }
            if (table.Count == 0) return false;
            lines = table;
            warned.Clear();
            return true;
        }

        // Statics outlive a play session when the Editor is set not to reload scripts on Play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            lines = null;
            warned.Clear();
        }
    }
}
