using System.Collections;
using TMPro;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// A floor pad with a statement floating above it. Standing on it and holding still affirms the statement.
    /// Each pad has a twin behind the glass, where the double stands when the player stands here.
    /// Nothing says which statements the facility approves of: every pad looks the same, and there is only the
    /// wording to go on. The verdict shows on a pad once it has been affirmed (<see cref="Reveal"/>), not before.
    /// </summary>
    public class AnswerPad : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly Color CorrectColor = new Color(0.27f, 0.86f, 0.8f);
        static readonly Color IncorrectColor = new Color(1f, 0.52f, 0.36f);
        static readonly Color PlainColor = new Color(0.75f, 0.82f, 0.86f);

        public float radius = 0.85f;
        public Renderer ring;
        public Transform fill;
        public Renderer fillRenderer;

        [Header("This side")]
        public GameObject panel;
        public TextMeshPro statement;
        public TextMeshPro label;

        [Header("Behind the glass")]
        public Renderer twinRing;
        public GameObject twinPanel;
        public TextMeshPro twinStatement;
        public TextMeshPro twinLabel;
        public Light twinGlow;

        public bool Incorrect { get; private set; }
        public bool Active { get; private set; }

        MaterialPropertyBlock block;
        Vector3 fillScale = Vector3.one;
        float progress, hot, shown;
        Color ringColor = Color.white, twinColor = Color.white;
        bool initialized, revealed;

        void Init()
        {
            if (initialized) return;
            initialized = true;
            block = new MaterialPropertyBlock();
            if (fill != null) fillScale = fill.localScale;
            SetVisible(0f);
        }

        void Awake() => Init();

        public bool Contains(Vector3 worldPosition)
        {
            Vector3 d = worldPosition - transform.position;
            d.y = 0f;
            return d.sqrMagnitude <= radius * radius;
        }

        /// <summary>
        /// Put a statement on the pad. <paramref name="incorrect"/> is what the facility makes of it, which the pad
        /// keeps to itself until the statement has been affirmed.
        /// </summary>
        public void Show(string text, bool incorrect)
        {
            Init();
            Incorrect = incorrect;
            Active = true;
            revealed = false;
            progress = 0f;
            statement.text = text;
            label.text = "";
            ringColor = twinColor = PlainColor;
            if (twinStatement != null) twinStatement.text = text;
            if (twinLabel != null) twinLabel.text = "";
            if (twinGlow != null) twinGlow.color = new Color(0.7f, 0.85f, 0.9f);
            StopAllCoroutines();
            StartCoroutine(Tween.Run(0.7f, k => SetVisible(Mathf.Lerp(shown, 1f, k)), Ease.OutCubic));
        }

        public void Hide()
        {
            Init();
            Active = false;
            progress = 0f;
            StopAllCoroutines();
            if (gameObject.activeInHierarchy) StartCoroutine(Tween.Run(0.6f, k => SetVisible(Mathf.Lerp(shown, 0f, k)), Ease.OutCubic));
            else SetVisible(0f);
        }

        void SetVisible(float a)
        {
            shown = a;
            if (statement != null) statement.alpha = a;
            if (label != null) label.alpha = a;
            if (twinStatement != null) twinStatement.alpha = a * 0.9f;
            if (twinLabel != null) twinLabel.alpha = a;
            if (panel != null) panel.SetActive(a > 0.01f);
            if (twinPanel != null) twinPanel.SetActive(revealed && a > 0.01f);
            if (twinGlow != null) twinGlow.intensity = a * (revealed && Incorrect ? 1.6f : 0.5f);
            Paint();
        }

        public void SetProgress(float p, bool standing)
        {
            progress = Mathf.Clamp01(p);
            hot = Mathf.MoveTowards(hot, standing ? 1f : 0f, Time.deltaTime * 5f);
            Paint();
        }

        void Paint()
        {
            if (block == null) return;
            float level = (0.9f + 1.6f * hot + 2.2f * progress) * shown;
            if (ring != null)
            {
                ring.GetPropertyBlock(block);
                block.SetColor(EmissionId, ringColor * level);
                ring.SetPropertyBlock(block);
            }
            if (twinRing != null)
            {
                twinRing.GetPropertyBlock(block);
                block.SetColor(EmissionId, twinColor * (level * 0.9f));
                twinRing.SetPropertyBlock(block);
            }
            if (fill != null)
            {
                float s = Ease.OutCubic(progress);
                fill.localScale = new Vector3(fillScale.x * s, fillScale.y, fillScale.z * s);
                if (fillRenderer != null)
                {
                    fillRenderer.enabled = progress > 0.01f && shown > 0.1f;
                    fillRenderer.GetPropertyBlock(block);
                    block.SetColor(EmissionId, ringColor * 1.8f);
                    fillRenderer.SetPropertyBlock(block);
                }
            }
        }

        /// <summary>The statement has been affirmed: now the facility says what it makes of it, on both sides of the glass.</summary>
        public void Reveal()
        {
            revealed = true;
            string verdict = Incorrect ? "INCORRECT" : "CORRECT";
            Color color = Incorrect ? IncorrectColor : CorrectColor;
            label.text = verdict;
            label.color = color;
            if (twinLabel != null)
            {
                twinLabel.text = verdict;
                twinLabel.color = color;
            }
            if (twinGlow != null) twinGlow.color = Incorrect ? new Color(1f, 0.7f, 0.4f) : new Color(0.7f, 0.85f, 0.9f);
            ringColor = twinColor = color;
            SetVisible(shown);
        }
    }
}
