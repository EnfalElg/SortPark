using UnityEngine;

namespace BallSort
{
    /// <summary>
    /// Short win confetti: two cannons at the bottom corners of the camera view fire one burst each, up and inward.
    /// Particle values are authored for <see cref="referenceOrthographicSize"/> and scaled to the actual camera,
    /// so the celebration covers the screen at any aspect or zoom. World-space particles drawn above the board.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ConfettiCelebration : MonoBehaviour
    {
        [SerializeField] private ParticleSystem leftCannon;
        [SerializeField] private ParticleSystem rightCannon;
        [Tooltip("Camera orthographic size the particle speed, size and gravity are authored for.")]
        [Min(0.1f)] [SerializeField] private float referenceOrthographicSize = 5f;
        [Tooltip("Cannon tilt from vertical toward the screen center, in degrees.")]
        [Range(0f, 60f)] [SerializeField] private float cannonTilt = 22f;

        private struct Authored
        {
            public ParticleSystem.MinMaxCurve Speed;
            public ParticleSystem.MinMaxCurve Size;
            public float Gravity;
        }

        private Authored leftAuthored;
        private Authored rightAuthored;

        public bool IsPlaying => (leftCannon != null && leftCannon.IsAlive(true)) || (rightCannon != null && rightCannon.IsAlive(true));

        private void Awake()
        {
            leftAuthored = Capture(leftCannon);
            rightAuthored = Capture(rightCannon);
        }

        public void Play(Camera viewCamera)
        {
            if (viewCamera == null || !viewCamera.orthographic)
            {
                Debug.LogWarning($"{name}: confetti needs an orthographic camera.", this);
                return;
            }

            float halfHeight = viewCamera.orthographicSize;
            float halfWidth = halfHeight * viewCamera.aspect;
            Vector3 center = viewCamera.transform.position;
            float k = halfHeight / referenceOrthographicSize;

            Fire(leftCannon, leftAuthored, new Vector3(center.x - halfWidth, center.y - halfHeight, 0f), -cannonTilt, k);
            Fire(rightCannon, rightAuthored, new Vector3(center.x + halfWidth, center.y - halfHeight, 0f), cannonTilt, k);
        }

        public void StopImmediate()
        {
            if (leftCannon != null) leftCannon.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (rightCannon != null) rightCannon.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // Positive tilt leans the cannon to the left (counter-clockwise), i.e. the right cannon aims inward.
        private static void Fire(ParticleSystem cannon, Authored authored, Vector3 position, float tilt, float scale)
        {
            if (cannon == null) return;

            cannon.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            cannon.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, tilt));

            // Speed, size and gravity scaled together keep the trajectories' shape at any camera size.
            ParticleSystem.MainModule main = cannon.main;
            main.startSpeed = Scaled(authored.Speed, scale);
            main.startSize = Scaled(authored.Size, scale);
            main.gravityModifierMultiplier = authored.Gravity * scale;
            cannon.Play(true);
        }

        private static ParticleSystem.MinMaxCurve Scaled(ParticleSystem.MinMaxCurve curve, float scale)
        {
            switch (curve.mode)
            {
                case ParticleSystemCurveMode.Constant:
                    curve.constant *= scale;
                    break;
                case ParticleSystemCurveMode.TwoConstants:
                    curve.constantMin *= scale;
                    curve.constantMax *= scale;
                    break;
                default:
                    curve.curveMultiplier *= scale;
                    break;
            }
            return curve;
        }

        private static Authored Capture(ParticleSystem cannon)
        {
            if (cannon == null) return default;
            ParticleSystem.MainModule main = cannon.main;
            return new Authored
            {
                Speed = main.startSpeed,
                Size = main.startSize,
                Gravity = main.gravityModifierMultiplier
            };
        }
    }
}
