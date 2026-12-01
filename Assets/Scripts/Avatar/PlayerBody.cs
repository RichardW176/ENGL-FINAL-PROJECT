using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// The player's own body. The first-person camera never renders it (it sits on the PlayerBody layer);
    /// mirrors do. Tilts the head with the view and bobs a little while walking so the reflection feels alive.
    /// </summary>
    public class PlayerBody : MonoBehaviour
    {
        public PlayerController player;
        public AvatarAppearance avatar;

        float bob;

        void LateUpdate()
        {
            if (player == null || avatar == null) return;
            if (avatar.headPivot != null)
                avatar.headPivot.localRotation = Quaternion.Euler(Mathf.Clamp(player.Pitch, -40f, 40f) * 0.7f, 0f, 0f);
            bob += Time.deltaTime * 7f * player.Speed01;
            transform.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(bob)) * 0.02f * player.Speed01, 0f);
        }
    }
}
