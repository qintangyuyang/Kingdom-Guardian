using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>离弦的箭独立飞行，射手改令或死亡不会使已经发射的箭消失。</summary>
    public sealed class ArrowProjectile : MonoBehaviour
    {
        private UnitActor _target;
        private float _damage;
        private float _speed;

        public static void Launch(Sprite sprite, Vector3 origin, UnitActor target, float damage, float speed)
        {
            var arrow = new GameObject("Arrow").AddComponent<ArrowProjectile>();
            arrow._target = target;
            arrow._damage = damage;
            arrow._speed = speed;
            var renderer = arrow.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerName = "instance";
            renderer.sortingOrder = 20;

            var direction = (target.transform.position - origin).normalized;
            arrow.transform.position = origin + direction * 0.2f;
            arrow.transform.right = direction;
        }

        private void Update()
        {
            if (_target == null || !_target.isActiveAndEnabled || !_target.IsAlive)
            {
                Destroy(gameObject);
                return;
            }

            var destination = _target.transform.position;
            var delta = destination - transform.position;
            var step = _speed * Time.deltaTime;
            if (delta.sqrMagnitude <= step * step)
            {
                _target.Health.TakeDamage(_damage);
                Destroy(gameObject);
                return;
            }

            transform.right = delta;
            transform.position += delta.normalized * step;
        }
    }
}
