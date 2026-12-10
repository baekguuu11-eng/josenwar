using JoseonWar.Data;
using JoseonWar.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace JoseonWar.Render
{
    /// <summary>
    /// 병사를 큐브로 그린다(GPU 인스턴싱, 병사마다 GameObject를 만들지 않음).
    /// 위치·방향은 이전 틱과 현재 틱을 시계의 Alpha로 보간한다. 높이는 렌더에서만 정한다(시뮬은 x, z만).
    /// 진영색: 조선 파랑, 일본 빨강(확정 규칙 '그래픽').
    /// </summary>
    public class SoldierRenderer : MonoBehaviour
    {
        const int MaxPerCall = 1023;

        [Header("임시 모양(모델 단계에서 교체)")]
        [Tooltip("큐브 높이(m). 가로는 units.csv의 cube_width.")]
        public float soldierHeight = 1.7f;
        [Tooltip("큐브 앞뒤 두께 = cube_width × 이 값. 얇게 해서 바라보는 방향이 보이게 한다.")]
        public float depthRatio = 0.5f;

        public Color joseonColor = new Color(0.2f, 0.35f, 0.95f);
        public Color japanColor = new Color(0.85f, 0.2f, 0.2f);

        BattleSim sim;
        SimClock clock;
        Material material;
        Mesh mesh;
        Matrix4x4[] matrices;
        Bounds worldBounds;
        MaterialPropertyBlock joseonProps;
        MaterialPropertyBlock japanProps;
        bool[] unitIsJoseon;

        public void Init(BattleSim sim, SimClock clock, Material material, Bounds worldBounds)
        {
            this.sim = sim;
            this.clock = clock;
            this.material = material;
            this.worldBounds = worldBounds;
            mesh = CubeMeshFactory.Create();
            matrices = new Matrix4x4[sim.Soldiers.Capacity];

            int baseColor = Shader.PropertyToID("_BaseColor");
            joseonProps = new MaterialPropertyBlock();
            joseonProps.SetColor(baseColor, joseonColor);
            japanProps = new MaterialPropertyBlock();
            japanProps.SetColor(baseColor, japanColor);

            // 부대 구성은 준비 단계 이후 바뀌지 않으므로 진영을 미리 정해 둔다
            unitIsJoseon = new bool[sim.Units.Count];
            for (int u = 0; u < sim.Units.Count; u++) unitIsJoseon[u] = sim.TypeOf(u).Faction == "joseon";
        }

        void LateUpdate()
        {
            if (sim == null || material == null) return;

            float a = clock.Alpha;
            SoldierArrays s = sim.Soldiers;
            UnitArrays units = sim.Units;

            for (int u = 0; u < units.Count; u++)
            {
                UnitType type = sim.TypeOf(u);
                var scale = new Vector3(type.CubeWidth, soldierHeight, type.CubeWidth * depthRatio);
                float y = soldierHeight * 0.5f;

                int first = units.FirstSoldier[u];
                int end = first + units.SoldierCount[u];
                int n = 0;
                for (int i = first; i < end; i++)
                {
                    if (!s.Alive[i]) continue;
                    float x = s.PrevX[i] + (s.PosX[i] - s.PrevX[i]) * a;
                    float z = s.PrevZ[i] + (s.PosZ[i] - s.PrevZ[i]) * a;
                    float h = s.PrevHeading[i] + FormationMath.WrapAngle(s.Heading[i] - s.PrevHeading[i]) * a;
                    matrices[first + n] = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, h * Mathf.Rad2Deg, 0f), scale);
                    n++;
                }
                if (n == 0) continue;

                var rp = new RenderParams(material)
                {
                    worldBounds = worldBounds,
                    matProps = unitIsJoseon[u] ? joseonProps : japanProps,
                    shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true,
                };
                for (int start = 0; start < n; start += MaxPerCall)
                {
                    int c = n - start < MaxPerCall ? n - start : MaxPerCall;
                    Graphics.RenderMeshInstanced(rp, mesh, 0, matrices, c, first + start);
                }
            }
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
