using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// The player's own body. The first-person camera never renders it (it sits on the PlayerBody layer);
    /// mirrors do. It tilts its head with the view and walks when she walks, each footfall landing with the
    /// footstep she hears, so the reflection is of someone actually crossing the room.
    /// </summary>
    public class PlayerBody : MonoBehaviour
    {
        public PlayerController player;
        public AvatarAppearance avatar;
        public AvatarGait gait;

        float walking;
        Vector2 heading = Vector2.up;

        void LateUpdate()
        {
            if (player == null || avatar == null) return;
            if (avatar.headPivot != null)
                avatar.headPivot.localRotation = Quaternion.Euler(Mathf.Clamp(player.Pitch, -40f, 40f) * 0.7f, 0f, 0f);
            if (gait == null) return;

            // Ease in and out of the stride, so she settles onto both feet when she stops instead of snapping there.
            float dt = Time.deltaTime;
            walking = Mathf.Lerp(walking, player.Speed01, 1f - Mathf.Exp(-9f * dt));
            Vector3 v = player.transform.InverseTransformDirection(player.Velocity);
            var going = new Vector2(v.x, v.z);
            if (going.sqrMagnitude > 0.04f) heading = Vector2.Lerp(heading, going.normalized, 1f - Mathf.Exp(-12f * dt));
            gait.Pose(player.StridePhase, walking, heading);
        }
    }
}
