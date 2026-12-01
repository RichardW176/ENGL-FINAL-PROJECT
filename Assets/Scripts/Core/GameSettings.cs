using System;
using UnityEngine;

namespace CleanInstall
{
    /// <summary>Player-facing options. Stored as JSON in PlayerPrefs so it also works in a browser build.</summary>
    [Serializable]
    public class GameSettings
    {
        const string Key = "cleaninstall.settings.v1";

        public float masterVolume = 0.8f;
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.9f;
        public bool voiceBlips = true;

        public float mouseSensitivity = 0.5f;   // 0..1
        public float stickSensitivity = 0.5f;   // 0..1
        public bool invertY = false;
        public float fieldOfView = 70f;         // 60..95
        public bool headBob = true;

        public int subtitleSize = 1;            // 0 small, 1 medium, 2 large
        public bool subtitleBackground = true;
        public float textSpeed = 1f;            // 0.5 slow .. 2 fast
        public bool reduceFlashing = false;

        public bool fullscreen = true;
        public bool vsync = true;

        public event Action Changed;

        /// <summary>Degrees of camera rotation per pixel of mouse movement.</summary>
        public float MouseDegreesPerPixel => Mathf.Lerp(0.03f, 0.22f, mouseSensitivity);

        /// <summary>Degrees per second at full stick deflection.</summary>
        public float StickDegreesPerSecond => Mathf.Lerp(70f, 260f, stickSensitivity);

        public float SubtitleFontSize => subtitleSize switch { 0 => 26f, 2 => 40f, _ => 32f };

        /// <summary>Scale applied to flashes, shakes and glitches.</summary>
        public float FlashScale => reduceFlashing ? 0.25f : 1f;

        public static GameSettings Load()
        {
            GameSettings s = null;
            if (PlayerPrefs.HasKey(Key))
            {
                try { s = JsonUtility.FromJson<GameSettings>(PlayerPrefs.GetString(Key)); }
                catch (Exception) { s = null; }
            }
            s ??= new GameSettings();
            s.Sanitize();
            return s;
        }

        void Sanitize()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            musicVolume = Mathf.Clamp01(musicVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            mouseSensitivity = Mathf.Clamp01(mouseSensitivity);
            stickSensitivity = Mathf.Clamp01(stickSensitivity);
            fieldOfView = Mathf.Clamp(fieldOfView, 60f, 95f);
            subtitleSize = Mathf.Clamp(subtitleSize, 0, 2);
            textSpeed = Mathf.Clamp(textSpeed, 0.5f, 2f);
        }

        public void Save()
        {
            Sanitize();
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        /// <summary>Pushes the options into the engine and notifies listeners (camera, audio, subtitles).</summary>
        public void Apply(bool applyDisplay = false)
        {
            Sanitize();
            AudioListener.volume = masterVolume;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            if (!vsync && Application.targetFrameRate <= 0) Application.targetFrameRate = 120;
            if (vsync) Application.targetFrameRate = -1;

            if (applyDisplay && !Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer)
            {
                if (fullscreen)
                {
                    var r = Screen.currentResolution;
                    Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
                }
            }
            Changed?.Invoke();
        }
    }
}
