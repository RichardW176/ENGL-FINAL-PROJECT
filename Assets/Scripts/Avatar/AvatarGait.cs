using UnityEngine;

namespace CleanInstall
{
    /// <summary>
    /// How she walks. Her legs and arms hang from pivots (hip, knee, ankle; shoulder, elbow). This poses them
    /// for a point in the stride and sets the whole figure down so that her lower foot stays on the floor.
    /// It does not decide when she walks: whoever moves her says where in the stride she is (PlayerBody for the
    /// body seen in mirrors, in step with the footsteps; MirrorDouble for the double).
    /// </summary>
    public class AvatarGait : MonoBehaviour
    {
        [Tooltip("The whole figure. It sinks and sways a little with each step.")]
        public Transform rig;
        public Transform hipL, hipR, kneeL, kneeR, ankleL, ankleR;
        public Transform shoulderL, shoulderR, elbowL, elbowR;

        [Header("Legs (degrees)")]
        public float hipForward = 25f;
        public float hipBack = 20f;
        [Tooltip("How far the knee folds as the leg comes through.")]
        public float kneeLift = 58f;
        [Tooltip("The give in the knee as the foot takes her weight.")]
        public float kneeLoad = 9f;
        public float toePush = 24f;
        public float toeUp = 9f;
        [Tooltip("How far the legs part when she steps sideways.")]
        public float sideStep = 13f;

        [Header("Arms (degrees)")]
        public float armSwing = 19f;
        public float elbowBend = 9f;
        public float elbowSwing = 16f;

        [Header("Body")]
        public float lean = 2.5f;
        public float sway = 0.012f;
        [Tooltip("Sole of the foot, heel and toe, relative to the ankle.")]
        public Vector3 heel = new Vector3(0f, -0.085f, -0.075f);
        public Vector3 toe = new Vector3(0f, -0.085f, 0.175f);

        Vector3 kneeAtL, kneeAtR, ankleAtL, ankleAtR;
        bool ready;

        void Awake() => Init();

        void Init()
        {
            if (ready) return;
            ready = true;
            if (kneeL != null) kneeAtL = kneeL.localPosition;
            if (kneeR != null) kneeAtR = kneeR.localPosition;
            if (ankleL != null) ankleAtL = ankleL.localPosition;
            if (ankleR != null) ankleAtR = ankleR.localPosition;
        }

        /// <summary>
        /// Puts her at a point in the stride.
        /// </summary>
        /// <param name="phase">Radians. A full turn is two steps: her left heel lands at 0, her right at π.</param>
        /// <param name="amount">0 standing still, 1 walking.</param>
        /// <param name="heading">Which way she is going relative to the way she faces: (0, 1) ahead, (1, 0) to her right.</param>
        public void Pose(float phase, float amount, Vector2 heading)
        {
            Init();
            if (hipL == null || hipR == null) return;
            amount = Mathf.Clamp01(amount);
            if (heading.sqrMagnitude > 1f) heading.Normalize();
            float along = heading.y, across = heading.x;
            float stride = heading.magnitude * amount;

            // Stepping sideways her legs part and close together, once for each step; they never cross.
            float parted = sideStep * (0.5f - 0.5f * Mathf.Cos(phase * 2f)) * Mathf.Abs(across) * amount;

            float low = 0f;   // how far the lowest part of either foot has come up off the floor
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                float p = phase + (left ? 0f : Mathf.PI);
                float reach = Mathf.Cos(p);                       // +1 with the leg fully ahead (its heel landing), -1 fully behind
                float carried = Mathf.Max(0f, -Mathf.Sin(p + 0.45f));   // the leg is off the floor and coming through
                float loaded = Mathf.Max(0f, Mathf.Sin(p));             // the leg has her weight on it

                // Positive angles about X carry a limb backward; the knee only folds that way.
                float hip = -(reach > 0f ? hipForward : hipBack) * reach * along * amount;
                float knee = (kneeLift * Mathf.Pow(carried, 1.2f) + kneeLoad * loaded * loaded) * stride;
                // The foot stays level on the floor, points down as it pushes off and comes up a little to land on its heel.
                float landing = Mathf.Exp(-Sq(Mathf.DeltaAngle(0f, p * Mathf.Rad2Deg) * Mathf.Deg2Rad / 0.4f));
                float foot = (toePush * Mathf.Max(0f, -Mathf.Sin(p + 0.7f)) - toeUp * landing) * along * amount;
                float part = left ? -parted : parted;   // about Z, positive carries a leg toward her right

                Quaternion hipQ = Quaternion.Euler(hip, 0f, part);
                Quaternion kneeQ = Quaternion.Euler(knee, 0f, 0f);
                Quaternion ankleQ = Quaternion.Euler(foot - hip - knee, 0f, -part);
                var hipT = left ? hipL : hipR;
                var kneeT = left ? kneeL : kneeR;
                var ankleT = left ? ankleL : ankleR;
                hipT.localRotation = hipQ;
                if (kneeT != null) kneeT.localRotation = kneeQ;
                if (ankleT != null) ankleT.localRotation = ankleQ;

                // Where that leaves the sole, measured from the hip.
                Vector3 kneeAt = left ? kneeAtL : kneeAtR, ankleAt = left ? ankleAtL : ankleAtR;
                Quaternion toShin = hipQ * kneeQ, toFoot = toShin * ankleQ;
                Vector3 ankle = hipQ * kneeAt + toShin * ankleAt;
                float standing = kneeAt.y + ankleAt.y + heel.y;
                float sole = Mathf.Min((ankle + toFoot * heel).y, (ankle + toFoot * toe).y) - standing;
                low = i == 0 ? sole : Mathf.Min(low, sole);

                // The arm on the same side goes the other way, and bends as it comes forward.
                var shoulderT = left ? shoulderL : shoulderR;
                var elbowT = left ? elbowL : elbowR;
                if (shoulderT != null) shoulderT.localRotation = Quaternion.Euler(armSwing * reach * along * amount, 0f, 0f);
                if (elbowT != null) elbowT.localRotation = Quaternion.Euler(-(elbowBend + elbowSwing * Mathf.Max(0f, -reach)) * stride, 0f, 0f);
            }

            if (rig != null)
            {
                // Set her down by however far her lower foot has lifted, lean her into it, and shift her over the standing leg.
                rig.localPosition = new Vector3(-Mathf.Sin(phase) * sway * stride, -low, 0f);
                rig.localRotation = Quaternion.Euler(lean * along * amount, 0f, 0f);
            }
        }

        static float Sq(float v) => v * v;
    }
}
