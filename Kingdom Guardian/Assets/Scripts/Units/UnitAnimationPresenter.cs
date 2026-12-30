using KingdomGuardian.Core;
using KingdomGuardian.Resources;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>
    /// 唯一允许驱动单位 Animator 的组件。
    /// 它负责把逻辑状态和工具类型映射到现有动画控制器的状态名。
    /// Animator 仅负责表现，玩法代码不读取它的状态。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitAnimationPresenter : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField, Min(0.01f), Tooltip("受击时每次变淡及中间恢复的时长，单位为秒。")]
        private float hitFlashInterval = 0.06f;
        [SerializeField, Range(0f, 1f)] private float hitFlashOpacity = 0.3f;

        private UnitActor _actor;
        private string _currentStateName;
        private SpriteRenderer _spriteRenderer;
        private GameObject _healEffect;
        private int _appliedFacingSign;
        private float _hitFlashStart = -1f;
        private Color _colorBeforeHit;

        public string CurrentStateName => _currentStateName;

        private void Awake()
        {
            EnsureVisualReferences();
        }

        public void Initialize(UnitActor actor)
        {
            _actor = actor;
            _currentStateName = null;
            _appliedFacingSign = 0;
            EnsureVisualReferences();
            ApplyFacing(_actor.Movement.FacingDirectionX);
            ShowIdle();
        }

        private void EnsureVisualReferences()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>(true);
            }

            if (_spriteRenderer == null && animator != null)
            {
                _spriteRenderer = animator.GetComponent<SpriteRenderer>();
            }
        }

        public void SetVisible(bool visible)
        {
            EnsureVisualReferences();
            if (!visible)
            {
                EndHitFlash();
                HideHealEffect();
            }
            if (_spriteRenderer != null) _spriteRenderer.enabled = visible;
        }

        // 特效帧与士兵共用中心点，光圈已画在脚下。跟随根节点移动，换人时可复用。
        public void ShowHealEffect(GameObject prefab)
        {
            if (_healEffect == null && prefab != null)
                _healEffect = Instantiate(prefab, transform, false);
            if (_healEffect != null) _healEffect.SetActive(true);
        }

        public void HideHealEffect()
        {
            if (_healEffect != null) _healEffect.SetActive(false);
        }

        public void PlayHitFlash()
        {
            if (!GameSettings.Current.HitFlash || !isActiveAndEnabled || !_actor.IsAlive || _actor.IsSpawning ||
                _spriteRenderer == null || !_spriteRenderer.enabled) return;

            // 连续命中只重置计时，避免把半透明的颜色当作原色。
            if (_hitFlashStart < 0f) _colorBeforeHit = _spriteRenderer.color;
            _hitFlashStart = Time.time;
            UpdateHitFlash();
        }

        private void UpdateHitFlash()
        {
            var elapsed = Time.time - _hitFlashStart;
            if (!GameSettings.Current.HitFlash || elapsed >= 3f * hitFlashInterval)
            {
                EndHitFlash();
                return;
            }

            var color = _colorBeforeHit;
            if (elapsed < hitFlashInterval || elapsed >= 2f * hitFlashInterval)
            {
                color.a *= hitFlashOpacity;
            }
            _spriteRenderer.color = color;
        }

        private void EndHitFlash()
        {
            if (_hitFlashStart < 0f) return;
            if (_spriteRenderer != null) _spriteRenderer.color = _colorBeforeHit;
            _hitFlashStart = -1f;
        }

        private void OnDisable()
        {
            EndHitFlash();
            HideHealEffect();
        }

        private void Play(string stateName, bool restart = false, float speed = 1f)
        {
            if (string.IsNullOrEmpty(stateName) || (!restart && _currentStateName == stateName))
            {
                return;
            }

            EnsureVisualReferences();
            if (animator == null)
            {
                return;
            }

            animator.speed = speed;
            animator.Play(Animator.StringToHash(stateName), 0, 0f);
            _currentStateName = stateName;
        }

        private void LateUpdate()
        {
            if (_actor == null)
            {
                return;
            }

            if (_hitFlashStart >= 0f) UpdateHitFlash();
            ApplyFacing(_actor.Movement.FacingDirectionX);
        }

        /// <summary>
        /// 只通过 SpriteRenderer.flipX 水平翻转画面，不修改根节点缩放、碰撞体或选中高亮的缩放。
        /// 纯竖直移动时保持上一次的水平朝向。
        /// </summary>
        private void ApplyFacing(float horizontalDirection)
        {
            int facingSign;
            if (horizontalDirection < -0.001f)
            {
                facingSign = -1;
            }
            else if (horizontalDirection > 0.001f)
            {
                facingSign = 1;
            }
            else
            {
                return;
            }

            if (_appliedFacingSign == facingSign)
            {
                return;
            }

            EnsureVisualReferences();
            if (_spriteRenderer == null)
            {
                return;
            }

            _spriteRenderer.flipX = facingSign < 0;
            _appliedFacingSign = facingSign;
        }

        public void ShowIdle()
        {
            if (_actor == null)
            {
                return;
            }

            switch (_actor.Type)
            {
                case UnitType.Archer:
                    Play("Archer_Idle");
                    break;
                case UnitType.Lancer:
                    Play("Lancer_Idle");
                    break;
                case UnitType.Monk:
                    Play("Monk_Idle");
                    break;
                case UnitType.Pawn:
                    Play("Pawn_Idle");
                    break;
                case UnitType.Warrior:
                    Play("Warrior_Idle");
                    break;
            }
        }

        public void ShowRun()
        {
            if (_actor == null)
            {
                return;
            }

            Play("Run");
        }

        /// <summary>每次出手从第一帧播放。枪兵朝左时通过翻转复用右侧三个方向。</summary>
        public void ShowAttack(Vector2 direction, bool secondSwing, float interval)
        {
            switch (_actor.Type)
            {
                case UnitType.Archer:
                    Play("Archer_Shoot", true, 1f / interval);
                    break;
                case UnitType.Lancer:
                    Play(LancerAttack(direction), true, 1f / interval);
                    break;
                case UnitType.Warrior:
                    // 战士的原始挥砍动画在第 40 帧回到起始姿势。
                    Play(secondSwing ? "Warrior_Attack2" : "Warrior_Attack1", true, (40f / 60f) / interval);
                    break;
            }
        }

        private static string LancerAttack(Vector2 direction)
        {
            var angle = Mathf.Atan2(direction.y, Mathf.Abs(direction.x)) * Mathf.Rad2Deg;
            if (angle > 67.5f) return "Lancer_Up_Attack";
            if (angle > 22.5f) return "Lancer_UpRight_Attack";
            if (angle < -67.5f) return "Lancer_Down_Attack";
            if (angle < -22.5f) return "Lancer_DownRight_Attack";
            return "Lancer_Right_Attack";
        }

        public void ShowHeal()
        {
            if (_actor != null && _actor.Type == UnitType.Monk)
            {
                Play("Monk_Heal");
            }
        }

        public void ShowWorkerTravel(ResourceType resourceType)
        {
            Play(WorkerStateName(resourceType, true));
        }

        public void ShowWorkerGather(ResourceType resourceType)
        {
            Play(WorkerStateName(resourceType, false));
        }

        public void ShowWorkerCarry(ResourceType resourceType)
        {
            switch (resourceType)
            {
                case ResourceType.Gold:
                    Play("Pawn_Run_Gold");
                    break;
                case ResourceType.Wood:
                    Play("Pawn_Run_Wood");
                    break;
                case ResourceType.Sheep:
                    Play("Pawn_Run_Meat");
                    break;
            }
        }

        private static string WorkerStateName(ResourceType resourceType, bool travelling)
        {
            string tool;
            switch (resourceType)
            {
                case ResourceType.Gold:
                    tool = "Pickaxe";
                    break;
                case ResourceType.Wood:
                    tool = "Axe";
                    break;
                case ResourceType.Sheep:
                    tool = "Knife";
                    break;
                default:
                    return travelling ? "Run" : "Pawn_Idle";
            }

            return (travelling ? "Pawn_Run_" : "Pawn_Interact_") + tool;
        }
    }
}
