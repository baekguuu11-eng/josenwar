using JoseonWar.Controls;
using JoseonWar.Data;
using JoseonWar.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace JoseonWar.Render
{
    /// <summary>
    /// 병사를 큐브로 그린다(GPU 인스턴싱, 병사마다 GameObject를 만들지 않음).
    /// 위치·방향은 이전 틱과 현재 틱을 시계의 Alpha로 보간한다. 높이는 렌더에서만 정한다(시뮬은 x, z만).
    /// 진영색: 조선 파랑, 일본 빨강(확정 규칙 '그래픽'). 선택된 부대는 밝은 색(임시 표시, 깃발·윤곽은 체크리스트 8단계).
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
        public Color joseonSelectedColor = new Color(0.55f, 0.85f, 1f);
        public Color japanSelectedColor = new Color(1f, 0.6f, 0.45f);

        BattleSim sim;
        SimClock clock;
        Material material;
        Mesh mesh;
        Matrix4x4[] matrices;
        Bounds worldBounds;
        MaterialPropertyBlock joseonProps;
        MaterialPropertyBlock japanProps;
        MaterialPropertyBlock joseonSelectedProps;
        MaterialPropertyBlock japanSelectedProps;
        bool[] unitIsJoseon;
        UnitSelection selection;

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
            joseonSelectedProps = new MaterialPropertyBlock();
            joseonSelectedProps.SetColor(baseColor, joseonSelectedColor);
            japanSelectedProps = new MaterialPropertyBlock();
            japanSelectedProps.SetColor(baseColor, japanSelectedColor);

            // 부대 구성은 준비 단계 이후 바뀌지 않으므로 진영을 미리 정해 둔다
            unitIsJoseon = new bool[sim.Units.Count];
            for (int u = 0; u < sim.Units.Count; u++) unitIsJoseon[u] = sim.TypeOf(u).Faction == "joseon";
        }

        /// <summary>선택 표시에 쓸 선택 상태(선택 기능이 렌더러 크기를 쓰므로 생성 후 연결한다).</summary>
        public void SetSelection(UnitSelection selection)
        {
            this.selection = selection;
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
                    matProps = PropsFor(u),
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

        MaterialPropertyBlock PropsFor(int unit)
        {
            bool sel = selection != null && selection.IsSelected(unit);
            if (unitIsJoseon[unit]) return sel ? joseonSelectedProps : joseonProps;
            return sel ? japanSelectedProps : japanProps;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
