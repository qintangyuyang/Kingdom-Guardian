using System.Collections.Generic;
using UnityEngine;

namespace KingdomGuardian.Units
{
    /// <summary>离弦的箭独立飞行，射手改令或死亡不会使已经发射的箭消失。</summary>
    public sealed class ArrowProjectile : MonoBehaviour
    {
        private UnitActor _target;
        private UnitFaction _shooterFaction;
        private float _damage;
        private float _speed;

        private float _splashRadius;
        private float _splashDamage;

        public static void Launch(Sprite sprite, Vector3 origin, UnitActor target, UnitFaction shooterFaction, float damage, float speed,
            float splashRadius = 0f, float splashRatio = 0f)
        {
            var arrow = new GameObject("Arrow").AddComponent<ArrowProjectile>();
            arrow._target = target;
            arrow._shooterFaction = shooterFaction;
            arrow._damage = damage;
            arrow._speed = speed;
            arrow._splashRadius = splashRadius;
            arrow._splashDamage = damage * splashRatio;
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
            if (Time.timeScale == 0f) return;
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
                _target.ReceiveAttack(_damage, _shooterFaction);
                if (_splashRadius > 0f && _splashDamage > 0f) Splash(destination);
                Destroy(gameObject);
                return;
            }

            transform.right = delta;
            transform.position += delta.normalized * step;
        }

        private void Splash(Vector2 center)
        {
            // 与警戒搜索相同，先覆盖脚下碰撞体，再按命中时的单位中心距离结算。
            var hitUnits = new HashSet<UnitActor>();
            foreach (var collider in Physics2D.OverlapCircleAll(center, _splashRadius + 0.5f))
            {
                var unit = collider.GetComponentInParent<UnitActor>();
                if (unit == null || unit == _target || unit.Faction != UnitFaction.Enemy ||
                    !unit.isActiveAndEnabled || unit.IsSpawning || !unit.IsAlive ||
                    (unit.Movement.Position - center).sqrMagnitude > _splashRadius * _splashRadius ||
                    !hitUnits.Add(unit)) continue;
                unit.ReceiveAttack(_splashDamage, _shooterFaction);
            }
        }
    }
}
