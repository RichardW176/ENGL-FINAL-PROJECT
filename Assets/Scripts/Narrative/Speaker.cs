using UnityEngine;

namespace CleanInstall
{
    /// <summary>Who is talking: the label and colour shown on a subtitle, and the tone of their text blips.</summary>
    public class Speaker
    {
        public string name;
        public Color color;
        public string blip;
        public float pitch;
        public bool memory;   // remembered voices are set in italics, warm; the facility is upright, cool

        public Speaker(string name, string hex, string blip, float pitch, bool memory)
        {
            this.name = name;
            color = UI.Hex(hex);
            this.blip = blip;
            this.pitch = pitch;
            this.memory = memory;
        }
    }

    public static class Speakers
    {
        public static readonly Speaker Clarity = new Speaker("CLARITY", "8FE9DF", "blip_clarity", 1f, false);

        public static readonly Speaker Grandma = new Speaker("GRANDMA PEARL", "FFB85A", "blip_warm", 0.84f, true);
        public static readonly Speaker Mama = new Speaker("MAMA", "FF8A78", "blip_warm", 1.06f, true);
        public static readonly Speaker Vee = new Speaker("AUNT VEE", "F29AD8", "blip_warm", 1.22f, true);
        public static readonly Speaker Ray = new Speaker("UNCLE RAY", "A9E08A", "blip_warm", 0.68f, true);
        public static readonly Speaker Junie = new Speaker("JUNIE", "FFE672", "blip_warm", 1.62f, true);

        /// <summary>What a relative becomes after the facility "corrects" them.</summary>
        public static readonly Speaker Generic = new Speaker("RELATIVE (GENERIC)", "A9B4BB", "blip_system", 0.9f, false);

        public static readonly Speaker Water = new Speaker("THE WATER", "7CC4FF", "blip_double", 0.62f, true);
        public static readonly Speaker Reflection = new Speaker("REFLECTION", "E9C46A", "blip_double", 0.95f, true);
        public static readonly Speaker Zora = new Speaker(Story.Name.ToUpperInvariant(), "FFD27A", "blip_double", 0.95f, true);
    }

    /// <summary>Names that appear in more than one place.</summary>
    public static class Story
    {
        public const string Name = "Zora";
        public const string Designation = "UNIT 0417";
    }
}
