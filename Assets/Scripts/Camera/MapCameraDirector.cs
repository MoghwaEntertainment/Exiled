using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 맵별 카메라 세팅 구분.
    ///  1. 플레이어가 있는 CameraZone 의 Index 로 MapCamera 테이블 행을 찾는다 (구역 사이 틈에서는 마지막 구역 유지)
    ///  2. 그 행의 Camera_Offset 을 CameraFraming 에 넘기고 (0.3초 보간은 CameraFraming)
    ///  3. 그 행의 CamArea_Index 영역 안에 카메라를 가둔다 (없거나 해제되면 캐릭터가 들어 있는 기본 영역 = 맵 끝)
    ///  4. Trigger_Index 가 TRUE 가 되면 CamArea_Index 영역을 해제한다
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MapCameraDirector : MonoBehaviour
    {
        public MapCameraTable table;
        public PlayerController target;
        [Tooltip("구역 판정 위치 — 발에서 이만큼 위 (캐릭터 중심)")]
        public float probeHeight = 0.75f;

        public CameraZone CurrentZone { get; private set; }
        public MapCameraTable.Row CurrentRow { get; private set; }
        public string CurrentIndex => CurrentZone != null ? CurrentZone.index : null;
        public Vector2 TargetOffset => CurrentRow != null ? CurrentRow.offset : Vector2.zero;
        /// <summary>지금 카메라가 쓰는 이동 영역 (null = 제한 없음)</summary>
        public CameraArea CurrentArea { get; private set; }

        readonly List<Collider2D> overlaps = new List<Collider2D>(8);
        readonly HashSet<string> warned = new HashSet<string>();
        ContactFilter2D filter;

        void Awake()
        {
            filter = new ContactFilter2D { useTriggers = true };
        }

        void OnEnable()
        {
            GameTriggers.Changed += OnTriggerChanged;
        }

        void OnDisable()
        {
            GameTriggers.Changed -= OnTriggerChanged;
        }

        void Start()
        {
            ApplyTriggers();
            Refresh(true);
        }

        void Update()
        {
            Refresh(false);
        }

        /// <summary>clearWhenOutside: 구역 밖이면 세팅을 비운다 (텔레포트 직후)</summary>
        public void Refresh(bool clearWhenOutside)
        {
            if (target == null)
            {
                SetZone(null);
                CurrentArea = null;
                return;
            }
            Vector2 p = (Vector2)target.transform.position + Vector2.up * probeHeight;
            CameraZone best = null;
            float bestArea = float.MaxValue;
            int n = Physics2D.OverlapPoint(p, filter, overlaps);
            for (int i = 0; i < n; i++)
            {
                if (overlaps[i] == null || !overlaps[i].TryGetComponent(out CameraZone zone)) continue;
                Vector3 size = overlaps[i].bounds.size;
                float area = size.x * size.y;
                if (area >= bestArea) continue;
                bestArea = area;
                best = zone;
            }
            if (best != null || clearWhenOutside) SetZone(best);
            CurrentArea = ResolveArea(p);
        }

        /// <summary>구역 행의 CamArea_Index 영역 → 없으면 캐릭터가 들어 있는 기본 영역 중 가장 작은 것</summary>
        CameraArea ResolveArea(Vector2 p)
        {
            if (CurrentRow != null && CurrentRow.HasArea)
            {
                foreach (CameraArea a in CameraArea.All)
                    if (a != null && a.isActiveAndEnabled && a.index == CurrentRow.camAreaIndex) return a;
            }
            CameraArea best = null;
            float bestSize = float.MaxValue;
            foreach (CameraArea a in CameraArea.All)
            {
                if (a == null || !a.isActiveAndEnabled || !a.IsDefault) continue;
                Rect r = a.Bounds;
                if (!r.Contains(p)) continue;
                float size = r.width * r.height;
                if (size >= bestSize) continue;
                bestSize = size;
                best = a;
            }
            return best;
        }

        void SetZone(CameraZone zone)
        {
            MapCameraTable.Row row = zone != null && table != null ? table.Find(zone.index) : null;
            if (zone == CurrentZone && row == CurrentRow) return;
            CurrentZone = zone;
            CurrentRow = row;
            if (zone != null && row == null && warned.Add(zone.index ?? ""))
                Debug.LogWarning($"[Exiled] MapCamera 테이블에 Index {zone.index} 가 없습니다 — 기본 세팅으로 처리 ({zone.name})");
        }

        void OnTriggerChanged(string index, bool value) => ApplyTriggers();

        /// <summary>Trigger_Index 가 TRUE 인 행의 CamArea_Index 영역을 해제</summary>
        public void ApplyTriggers()
        {
            if (table == null) return;
            foreach (MapCameraTable.Row row in table.rows)
            {
                if (row == null || !row.HasTrigger || !row.HasArea) continue;
                if (GameTriggers.Get(row.triggerIndex)) CameraArea.SetActive(row.camAreaIndex, false);
            }
        }

        /// <summary>테스트용: 트리거를 모두 FALSE 로, 해제된 영역을 다시 켬</summary>
        public void ResetAll()
        {
            GameTriggers.ClearAll();
            CameraArea.ActivateAll();
        }
    }
}
