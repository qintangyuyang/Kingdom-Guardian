using System;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>播放一次烟雾，按动画的实际播放进度通知士兵。停用后可再次播放。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class DustEffect : MonoBehaviour
    {
        private Animator _animator;
        private Action _onFinished;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
        }

        public void Play(Action onFinished)
        {
            // 出生烟雾期间死亡时，丢弃原来的显形回调并从第一帧重新播放。
            _onFinished = onFinished;
            gameObject.SetActive(true);
            _animator.Play("Dust_02", 0, 0f);
            _animator.Update(0f);
        }

        private void LateUpdate()
        {
            if (_animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
            {
                return;
            }

            var finished = _onFinished;
            _onFinished = null;
            gameObject.SetActive(false);
            finished?.Invoke();
        }
    }
}
