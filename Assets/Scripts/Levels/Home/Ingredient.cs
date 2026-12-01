using UnityEngine;

namespace CleanInstall
{
    /// <summary>One ingredient of the family recipe, waiting on the counter.</summary>
    public class Ingredient : Carryable
    {
        [Tooltip("How a relative says it: \"Okra.\"")]
        public string spokenName = "";
        public WorldLabel nameLabel;

        protected override void Update()
        {
            base.Update();
            if (nameLabel != null)
            {
                nameLabel.Emphasis = Hovered ? 1f : 0f;
                nameLabel.Visibility = IsHeld || Consumed ? 0f : 1f;
            }
        }
    }
}
