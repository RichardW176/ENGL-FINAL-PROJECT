using System;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>The four memories the facility tries to delete, in the order the player meets them.</summary>
    public enum MemoryId { Porch = 0, Home = 1, Shore = 2, Mirror = 3 }

    public enum MemoryStatus { Pending = 0, Kept = 1, Lost = 2 }

    /// <summary>Linear progress through the game. Saved at every stage boundary.</summary>
    public enum Stage
    {
        Intake = 0,
        HallToHome = 1,
        Home = 2,
        HallToShore = 3,
        Shore = 4,
        HallToMirror = 5,
        Mirror = 6,
        Release = 7,
    }

    /// <summary>What the facility has done to the player's appearance. Derived entirely from <see cref="GameState"/>.</summary>
    public struct Appearance : IEquatable<Appearance>
    {
        public bool hairStandardized;   // Memory 00 (the costume, the braids) lost, or not yet won back
        public bool toneNeutralized;    // Home lost: warmth drained
        public bool hueCorrected;       // The Shore lost: shifted toward the facility default
        public bool eyesStandardized;   // The Mirror lost

        public int Count => (hairStandardized ? 1 : 0) + (toneNeutralized ? 1 : 0) + (hueCorrected ? 1 : 0) + (eyesStandardized ? 1 : 0);

        public bool Equals(Appearance o) =>
            hairStandardized == o.hairStandardized && toneNeutralized == o.toneNeutralized &&
            hueCorrected == o.hueCorrected && eyesStandardized == o.eyesStandardized;
    }

    [Serializable]
    public class GameState
    {
        public const int MemoryCount = 4;
        public const int StandingPerMemory = 20;

        public int stage;
        public int[] memory = new int[MemoryCount];
        public float[] integrity = new float[MemoryCount];
        public bool appearanceStandardized;   // set at the intake mirror, before the first puzzle
        public bool nameKnown;                // someone has called her by her name
        public bool finished;
        public float playSeconds;

        public Stage Stage { get => (Stage)stage; set => stage = (int)value; }

        public MemoryStatus Get(MemoryId id) => (MemoryStatus)memory[(int)id];
        public float Integrity(MemoryId id) => integrity[(int)id];
        public bool Kept(MemoryId id) => Get(id) == MemoryStatus.Kept;
        public bool Lost(MemoryId id) => Get(id) == MemoryStatus.Lost;

        public void Set(MemoryId id, MemoryStatus status, float intact = 1f)
        {
            memory[(int)id] = (int)status;
            integrity[(int)id] = status == MemoryStatus.Kept ? Mathf.Clamp01(intact) : 0f;
        }

        public int KeptCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MemoryCount; i++) if (memory[i] == (int)MemoryStatus.Kept) n++;
                return n;
            }
        }

        public int LostCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MemoryCount; i++) if (memory[i] == (int)MemoryStatus.Lost) n++;
                return n;
            }
        }

        /// <summary>Release eligibility, 0-100. Every memory she keeps costs her standing.</summary>
        public int Standing => 100 - StandingPerMemory * KeptCount;

        public Appearance Appearance => new Appearance
        {
            hairStandardized = appearanceStandardized && !Kept(MemoryId.Porch),
            toneNeutralized = Lost(MemoryId.Home),
            hueCorrected = Lost(MemoryId.Shore),
            eyesStandardized = Lost(MemoryId.Mirror),
        };

        public static string StandingLabel(int standing)
        {
            if (standing >= 100) return "CLEARED FOR RELEASE";
            if (standing >= 80) return "UNDER REVIEW";
            if (standing >= 60) return "AT RISK";
            if (standing >= 40) return "NON-COMPLIANT";
            return "INELIGIBLE";
        }

        public GameState Clone() => JsonUtility.FromJson<GameState>(JsonUtility.ToJson(this));

        // ------------------------------------------------------------------ persistence
        const string SaveKey = "cleaninstall.save.v1";

        public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

        public void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static GameState Load()
        {
            if (!HasSave) return null;
            try
            {
                var s = JsonUtility.FromJson<GameState>(PlayerPrefs.GetString(SaveKey));
                if (s == null || s.memory == null || s.memory.Length != MemoryCount) return null;
                if (s.integrity == null || s.integrity.Length != MemoryCount) s.integrity = new float[MemoryCount];
                s.stage = Mathf.Clamp(s.stage, 0, (int)Stage.Release);
                return s;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static void DeleteSave()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Static facts about each memory: names, the facility's flag, and one line of description.</summary>
    public static class Memories
    {
        public static readonly MemoryId[] All = { MemoryId.Porch, MemoryId.Home, MemoryId.Shore, MemoryId.Mirror };

        public static string Title(MemoryId id) => id switch
        {
            MemoryId.Porch => "THE COSTUME",   // (the id keeps its first name: saves and dev masks refer to it)
            MemoryId.Home => "HOME",
            MemoryId.Shore => "THE SHORE",
            _ => "THE MIRROR",
        };

        public static string Index(MemoryId id) => "MEMORY 0" + (int)id;

        public static string Flag(MemoryId id) => id switch
        {
            MemoryId.Porch => "flagged: fragmented",
            MemoryId.Home => "flagged: corrupted",
            MemoryId.Shore => "flagged: no source",
            _ => "flagged: recursive",
        };

        public static string Summary(MemoryId id) => id switch
        {
            MemoryId.Porch => "Halloween. Two coiled braids, a toy sword, a space princess.",   // Womack, pp. 5-6
            MemoryId.Home => "A kitchen full of voices. A recipe nobody wrote down.",          // Reed's "jes grew", in Nelson, p. 7
            MemoryId.Shore => "The water, and the country the unborn built under it.",          // Drexciya, in Gaskins, pp. 68-69
            _ => "Her shadow. Every time she has stood here before.",                           // Peele's Us, in Musser, p. 22
        };

        /// <summary>What the facility does to her profile when this memory goes.</summary>
        // The facility never says "race". It says "default", "neutral", "standard": the avatar that comes as the
        // default setting and the one-size-fits-all body in Alaoui (pp. 202, 204), the virtual worlds that play down
        // skin colour and hair texture in Spencer (p. 17), and the raceless, bodiless future Nelson describes being
        // sold (pp. 1, 4). Each correction is tied to a memory because, in those papers, the body is where the
        // history is kept.
        public static string Correction(MemoryId id) => id switch
        {
            MemoryId.Porch => "hair: default",
            MemoryId.Home => "tone: neutralized",
            MemoryId.Shore => "hue: corrected",
            _ => "eyes: standard",
        };
    }
}
