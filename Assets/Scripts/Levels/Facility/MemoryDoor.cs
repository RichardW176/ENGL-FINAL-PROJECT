using TMPro;
using UnityEngine;

namespace CleanInstall
{
    public enum MemoryDoorState { Dormant, Ready, Retained, Cleaned }

    /// <summary>A door in the hall that leads into one memory. Shows the facility's label and, afterwards, the outcome.</summary>
    public class MemoryDoor : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public MemoryId memory;
        public Interactable interactable;
        public SlidingDoor door;
        public TextMeshPro indexText, titleText, flagText, statusText;
        public Renderer[] frameLights;
        public Light glow;
        [Tooltip("Where the player stands after coming back out.")]
        public Transform arrivePoint;
        [Tooltip("Bright plane behind the panels, revealed when the door opens.")]
        public GameObject lightWell;

        MemoryDoorState state;
        MaterialPropertyBlock block;
        Color lightColor = Color.black;
        float pulse;

        public MemoryDoorState State => state;

        public void SetState(MemoryDoorState next)
        {
            state = next;
            if (block == null) block = new MaterialPropertyBlock();
            if (indexText != null) indexText.text = Memories.Index(memory);
            if (titleText != null) titleText.text = Memories.Title(memory);
            if (flagText != null) flagText.text = Memories.Flag(memory);
            if (interactable != null)
            {
                interactable.available = next == MemoryDoorState.Ready;
                interactable.verb = "Enter";
                interactable.label = Memories.Title(memory);
            }
            switch (next)
            {
                case MemoryDoorState.Ready:
                    lightColor = UI.C.Teal;
                    SetStatus("READY", UI.C.Teal);
                    break;
                case MemoryDoorState.Retained:
                    lightColor = UI.C.Amber;
                    SetStatus("RETAINED", UI.C.Amber);
                    break;
                case MemoryDoorState.Cleaned:
                    lightColor = UI.C.Mist * 0.6f;
                    SetStatus("CLEANED", UI.C.Mist);
                    break;
                default:
                    lightColor = UI.C.Mist * 0.25f;
                    SetStatus("QUEUED", UI.C.Mute);
                    break;
            }
            if (lightWell != null) lightWell.SetActive(false);
            Paint(1f);
        }

        void SetStatus(string text, Color color)
        {
            if (statusText == null) return;
            statusText.text = text;
            statusText.color = color;
        }

        void Update()
        {
            if (state != MemoryDoorState.Ready) return;
            pulse += Time.deltaTime * 2.2f;
            Paint(0.72f + 0.28f * Mathf.Sin(pulse));
        }

        void Paint(float k)
        {
            if (block == null) block = new MaterialPropertyBlock();
            Color c = lightColor * (2.4f * k);
            if (frameLights != null)
                foreach (var r in frameLights)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(EmissionId, c);
                    r.SetPropertyBlock(block);
                }
            if (glow != null)
            {
                glow.color = lightColor;
                glow.intensity = (state == MemoryDoorState.Dormant ? 0.15f : 1.3f) * k;
            }
        }

        /// <summary>The panels part on white light: she is about to step in.</summary>
        public void OpenToMemory()
        {
            if (lightWell != null) lightWell.SetActive(true);
            if (door != null) door.SetOpen(true);
        }
    }
}
