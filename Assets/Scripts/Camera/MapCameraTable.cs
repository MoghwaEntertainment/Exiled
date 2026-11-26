using System;
using System.Collections.Generic;
using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 맵 구역별 카메라 세팅. 원본은 Assets/Table/MapCamera.xlsm 의 MapCamera 시트 (MapCameraImporter 가 반영).
    /// Index: 1000 단위 지역넘버 + 10 단위 룸넘버 + 1 단위 룸 성격 (0 필드, 1 아레나, 2 보스)
    /// </summary>
    [CreateAssetMenu(menuName = "Exiled/Map Camera Table", fileName = "MapCameraTable")]
    public class MapCameraTable : ScriptableObject
    {
        [Serializable]
        public class Row
        {
            public string index;
            [Tooltip("Camera_Offset X / Y (m): 캐릭터 좌표 + X / Y 로 카메라 위치. X 는 월드 기준 (바라보는 방향과 무관). 기본 위치(가로 4:6 / 세로 바닥 라인)에 더해진다")]
            public Vector2 offset;
            [Tooltip("Camera_Offset X_Facing (m): 캐릭터가 바라보는 방향으로 + X_Facing. 음수면 뒤쪽. 방향 전환 시 함께 반전")]
            [UnityEngine.Serialization.FormerlySerializedAs("facingOffsetX")]
            public float xFacing;
            [Tooltip("체크할 트리거. 0 = 없음")]
            public string triggerIndex;
            [Tooltip("이 구역에서 쓰는 카메라 이동 영역 (CameraArea.index). 트리거가 TRUE 가 되면 해제. 0 = 기본 영역 (맵 끝)")]
            [UnityEngine.Serialization.FormerlySerializedAs("camBlockerIndex")]
            public string camAreaIndex;

            public bool HasTrigger => GameTriggers.IsSet(triggerIndex);
            public bool HasArea => GameTriggers.IsSet(camAreaIndex);

            /// <summary>1 단위 자리 = 룸 성격</summary>
            public string RoomTypeName
            {
                get
                {
                    if (string.IsNullOrEmpty(index)) return "-";
                    switch (index[index.Length - 1])
                    {
                        case '0': return "필드";
                        case '1': return "아레나";
                        case '2': return "보스";
                        default: return "?";
                    }
                }
            }
        }

        public List<Row> rows = new List<Row>();

        public Row Find(string index)
        {
            if (string.IsNullOrEmpty(index)) return null;
            foreach (Row row in rows)
                if (row != null && row.index == index) return row;
            return null;
        }
    }
}
