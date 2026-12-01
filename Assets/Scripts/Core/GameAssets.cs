using TMPro;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// Shared references that code-built systems (UI, avatar, effects) need at runtime.
    /// A single instance lives at Resources/GameAssets so it is always included in a build.
    /// </summary>
    public class GameAssets : ScriptableObject
    {
        [Header("Fonts")]
        public TMP_FontAsset sans;
        public TMP_FontAsset sansBold;
        public TMP_FontAsset sansItalic;
        public TMP_FontAsset mono;
        public TMP_FontAsset monoBold;

        [Header("Avatar")]
        public GameObject avatarPrefab;

        [Header("Shaders")]
        public Shader uiInvert;
        public Shader uiScan;

        static GameAssets instance;

        public static GameAssets I
        {
            get
            {
                if (instance == null) instance = Resources.Load<GameAssets>("GameAssets");
                if (instance == null)
                {
                    Debug.LogError("Resources/GameAssets is missing. Fonts and shared assets will fall back to defaults.");
                    instance = CreateInstance<GameAssets>();
                }
                return instance;
            }
        }
    }
}
