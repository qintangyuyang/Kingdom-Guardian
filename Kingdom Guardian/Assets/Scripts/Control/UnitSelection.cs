using System;
using KingdomGuardian.Units;
using UnityEngine;

namespace KingdomGuardian.Control
{
    /// <summary>保存单选状态，并提供一个选中变化事件。</summary>
    [DisallowMultipleComponent]
    public sealed class UnitSelection : MonoBehaviour
    {
        public UnitActor Current { get; private set; }
        public event Action<UnitActor, UnitActor> SelectionChanged;

        public void Select(UnitActor unit)
        {
            if (unit != null && (!unit.IsAlive || unit.Faction != UnitFaction.Player))
            {
                return;
            }
            if (Current == unit)
            {
                return;
            }

            var previous = Current;
            if (previous != null)
            {
                previous.SetSelected(false);
            }

            Current = unit;
            if (Current != null)
            {
                Current.SetSelected(true);
            }
            SelectionChanged?.Invoke(previous, Current);
        }

        public void Clear()
        {
            Select(null);
        }

        private void OnDisable()
        {
            if (Current != null)
            {
                Current.SetSelected(false);
            }
            Current = null;
        }
    }
}
