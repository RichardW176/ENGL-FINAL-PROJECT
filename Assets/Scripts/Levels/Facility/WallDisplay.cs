using TMPro;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>A screen in the hall showing the facility's file on her: portrait, eligibility, and a remark.</summary>
    public class WallDisplay : MonoBehaviour
    {
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public Renderer portrait;
        public TextMeshPro idText, percentText, statusText, messageText;
        public Renderer bar;
        [Tooltip("Parent of the bar, placed at its left end; scaled along Z to show the percentage.")]
        public Transform barPivot;

        MaterialPropertyBlock block;
        bool initialized;

        void Init()
        {
            if (initialized) return;
            initialized = true;
            block = new MaterialPropertyBlock();
        }

        public void Refresh(GameState s, string message)
        {
            Init();
            int standing = s.Standing;
            Color c = ProfileCard.StandingColor(standing);
            if (idText != null) idText.text = s.nameKnown ? Story.Designation + "  /  <i>" + Story.Name + "</i> (unverified)" : Story.Designation;
            if (percentText != null)
            {
                percentText.text = standing + "%";
                percentText.color = c;
            }
            if (statusText != null)
            {
                statusText.text = GameState.StandingLabel(standing);
                statusText.color = c;
            }
            if (messageText != null) messageText.text = message;
            if (bar != null)
            {
                if (barPivot != null) barPivot.localScale = new Vector3(1f, 1f, Mathf.Max(0.02f, standing / 100f));
                bar.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                bar.SetPropertyBlock(block);
            }
            if (portrait != null && Game.I != null && Game.I.Portrait != null && Game.I.Portrait.Texture != null)
            {
                portrait.GetPropertyBlock(block);
                block.SetTexture(BaseMapId, Game.I.Portrait.Texture);
                portrait.SetPropertyBlock(block);
            }
        }
    }
}
