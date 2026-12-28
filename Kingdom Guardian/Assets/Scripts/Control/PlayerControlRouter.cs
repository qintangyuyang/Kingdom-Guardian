using System.Collections.Generic;
using KingdomGuardian.Buildings;
using KingdomGuardian.Gameplay;
using KingdomGuardian.Resources;
using KingdomGuardian.Units;
using UnityEngine;

namespace KingdomGuardian.Control
{
    /// <summary>
    /// 场景级指令调度器：把一次点击解析为“选中单位”或给当前选中单位下达命令。
    /// 它不直接移动 Transform、修改血量或设置 Animator 状态。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnitSelection), typeof(PlayerInputReader))]
    public sealed class PlayerControlRouter : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private UnitSelection selection;
        [SerializeField] private PlayerInputReader inputReader;
        [SerializeField] private UnitRecruitment recruitment;
        [SerializeField, Min(0.05f)] private float pickRadius = 0.35f;
        [SerializeField, Min(0f), Tooltip("树木碰撞框外允许点击的额外距离。")]
        private float treePickPadding = 0.15f;

        private readonly List<UnitActor> _unitsInRange = new List<UnitActor>(8);

        public UnitSelection Selection => selection;
        public float PickRadius => pickRadius;
        public event System.Action<UnitRecruitment> RecruitRequested;

        public void Configure(Camera cameraToUse, UnitSelection selectionService, PlayerInputReader reader)
        {
            worldCamera = cameraToUse;
            selection = selectionService;
            inputReader = reader;
        }

        private void Awake()
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (selection == null) selection = GetComponent<UnitSelection>();
            if (inputReader == null) inputReader = GetComponent<PlayerInputReader>();
        }

        private void OnEnable()
        {
            if (inputReader != null)
            {
                inputReader.Tap += ProcessScreenTap;
            }
        }

        private void OnDisable()
        {
            if (inputReader != null)
            {
                inputReader.Tap -= ProcessScreenTap;
            }
        }

        public void ProcessScreenTap(Vector2 screenPosition, int pointerId)
        {
            if (worldCamera == null)
            {
                return;
            }

            var depth = Mathf.Abs(worldCamera.transform.position.z);
            if (depth <= 0f)
            {
                depth = worldCamera.nearClipPlane;
            }
            var world = worldCamera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, depth));
            ProcessWorldTap(new Vector2(world.x, world.y));
        }

        public void ProcessWorldTap(Vector2 worldPoint)
        {
            if (selection == null || Time.timeScale == 0f)
            {
                return;
            }

            // 只响应建筑本身，避免扩大点击半径后误触门前的新兵。
            if (recruitment != null && recruitment.ContainsEntrance(worldPoint))
            {
                selection.Clear();
                RecruitRequested?.Invoke(recruitment);
                return;
            }

            _unitsInRange.Clear();
            UnitActor nearestUnit = null;
            var nearestUnitDistance = float.PositiveInfinity;
            ResourceNode nearestResource = null;
            var nearestResourceDistance = float.PositiveInfinity;
            MainCastle clickedCastle = null;

            var hits = Physics2D.OverlapCircleAll(worldPoint, pickRadius);
            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit == null)
                {
                    continue;
                }

                var castle = hit.GetComponentInParent<MainCastle>();
                if (castle != null && castle.isActiveAndEnabled)
                {
                    clickedCastle = castle;
                }

                var unit = hit.GetComponentInParent<UnitActor>();
                if (unit != null && unit.IsAlive && !unit.IsSpawning && !_unitsInRange.Contains(unit))
                {
                    _unitsInRange.Add(unit);
                    var unitDistance = ((Vector2)unit.transform.position - worldPoint).sqrMagnitude;
                    if (unitDistance < nearestUnitDistance)
                    {
                        nearestUnitDistance = unitDistance;
                        nearestUnit = unit;
                    }
                }

                var resource = hit.GetComponentInParent<ResourceNode>();
                if (resource != null && resource.IsAvailable)
                {
                    if (resource.Type == ResourceType.Wood &&
                        (hit.ClosestPoint(worldPoint) - worldPoint).sqrMagnitude > treePickPadding * treePickPadding)
                    {
                        continue;
                    }

                    var resourceDistance = ((Vector2)resource.transform.position - worldPoint).sqrMagnitude;
                    if (resourceDistance < nearestResourceDistance)
                    {
                        nearestResourceDistance = resourceDistance;
                        nearestResource = resource;
                    }
                }
            }

            // 士兵的碰撞体在脚下，点击上半身时也可选中或下达攻击指令。
            if (clickedCastle == null && (nearestUnit == null || selection.Current?.Behaviour is WorkerBehaviour))
            {
                var bodyHits = Physics2D.OverlapCircleAll(worldPoint + Vector2.down * 0.3f, pickRadius);
                foreach (var hit in bodyHits)
                {
                    if (!hit.TryGetComponent<UnitActor>(out var unit) || !unit.IsAlive || unit.IsSpawning ||
                        _unitsInRange.Contains(unit)) continue;
                    var distance = ((Vector2)unit.transform.position - worldPoint).sqrMagnitude;
                    if (distance > pickRadius * pickRadius) continue;
                    _unitsInRange.Add(unit);
                    if (distance < nearestUnitDistance)
                    {
                        nearestUnitDistance = distance;
                        nearestUnit = unit;
                    }
                }
            }

            if (clickedCastle != null)
            {
                selection.Clear();
                clickedCastle.NotifyClicked();
                return;
            }

            var selected = selection.Current;
            if (selected != null && !selected.IsAlive)
            {
                selection.Clear();
                selected = null;
            }

            if (selected == null)
            {
                if (nearestUnit != null)
                {
                    selection.Select(nearestUnit);
                }
                return;
            }

            var tap = new WorldTap(worldPoint, nearestUnit, nearestResource, _unitsInRange);
            if (selected.Behaviour != null && selected.Behaviour.TryHandleTap(tap))
            {
                return;
            }

            if (nearestUnit != null)
            {
                if (nearestUnit != selected)
                {
                    selection.Select(nearestUnit);
                }
                return;
            }

            if (selected.Behaviour != null)
            {
                selected.Behaviour.HandleDefaultTap(tap);
            }
        }
    }
}
