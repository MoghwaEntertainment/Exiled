using UnityEngine;

namespace Exiled
{
    /// <summary>
    /// 카메라 프리팹(Assets/Prefabs/MainCamera.prefab) → 씬의 플레이어 연결.
    /// 프리팹은 씬 오브젝트를 가리킬 수 없어서, 비어 있는 참조만 Play 시작 때 채운다 (씬에서 이미 넣은 값은 그대로).
    /// 같은 오브젝트의 CameraFraming · MapCameraDirector · CompositionGuide · VirtualHud 보다 먼저 실행된다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class CameraPlayerLink : MonoBehaviour
    {
        [Tooltip("비워 두면 씬에서 PlayerController 를 찾는다")]
        public PlayerController player;

        void Awake() => Link();

        public void Link()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player == null) return;
            var combat = player.GetComponent<PlayerCombat>();

            var framing = GetComponent<CameraFraming>();
            var director = GetComponent<MapCameraDirector>();
            if (framing != null)
            {
                if (framing.target == null) framing.target = player;
                if (framing.director == null) framing.director = director;
            }
            if (director != null && director.target == null) director.target = player;

            var guide = GetComponent<CompositionGuide>();
            if (guide != null)
            {
                if (guide.framing == null) guide.framing = framing;
                if (guide.player == null) guide.player = player;
                if (guide.combat == null) guide.combat = combat;
            }

            var hud = GetComponent<VirtualHud>();
            if (hud != null)
            {
                if (hud.player == null) hud.player = player;
                if (hud.combat == null) hud.combat = combat;
            }
        }
    }
}
