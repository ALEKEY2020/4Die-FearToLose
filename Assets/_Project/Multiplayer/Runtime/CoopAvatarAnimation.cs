using UnityEngine;

namespace FourDie.Multiplayer
{
    /// <summary>Presentación local de la muestra del Host. No mueve la raíz de red.</summary>
    public sealed class CoopAvatarAnimation
    {
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int[] States =
        {
            Animator.StringToHash("Base Layer.Locomotion"),
            Animator.StringToHash("Base Layer.JumpStart"),
            Animator.StringToHash("Base Layer.InAir"),
            Animator.StringToHash("Base Layer.JumpLand")
        };
        private CoopAnimationPhase phase;
        public Animator Animator { get; }
        internal string Diagnostic => $"mezcla {Animator.GetFloat(Speed):F2} · Animator ×{Animator.speed:F2}";

        public CoopAvatarAnimation(GameObject model, Avatar avatar, RuntimeAnimatorController controller,
            ushort initial)
        {
            Animator = model.GetComponent<Animator>();
            if (Animator == null) Animator = model.AddComponent<Animator>();
            Animator.avatar = avatar;
            Animator.runtimeAnimatorController = controller;
            Animator.applyRootMotion = false;
            Animator.fireEvents = false;
            Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Animator.updateMode = AnimatorUpdateMode.Normal;
            Animator.enabled = true;
            Animator.Rebind();
            phase = CoopAnimationMotion.Phase(initial);
            Animator.SetFloat(Speed, CoopAnimationMotion.Speed(initial));
            Animator.Play(States[(int)phase], 0, 0f);
            Animator.Update(0f);
        }

        public void Apply(ushort sample, float deltaTime)
        {
            Animator.SetFloat(Speed, CoopAnimationMotion.Speed(sample), 0.06f, deltaTime);
            var next = CoopAnimationMotion.Phase(sample);
            if (next == phase) return;
            phase = next;
            Animator.CrossFadeInFixedTime(States[(int)phase], 0.075f, 0, 0f);
        }
    }
}
