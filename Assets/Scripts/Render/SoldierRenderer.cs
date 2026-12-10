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
    /// 진영색: 조선 파랑, 일본 빨강(확정 규칙 '그래픽'). 선택된 부대는 밝은 색, 패주 중인 부대는 흐린 색(임시 표시, 깃발·윤곽은 체크리스트 8단계).
    /// 시체는 쓰러진 어두운 큐브로 모두 남긴다(확정 규칙 '시체 전부 남김'). 맵 밖으로 달아난 병사는 그리지 않는다.
    /// </summary>
    public class SoldierRenderer : MonoBehaviour
    {
        const int MaxPerCall = 1023;
        const int StyleNormal = 0;
        const int StyleSelected = 1;
        const int StyleRouting = 2;
        const int StyleCorpse = 3;
        const int StyleCount = 4;

        [Header("임시 모양(모델 단계에서 교체)")]
        [Tooltip("큐브 높이(m). 가로는 units.csv의 cube_width.")]
        public float soldierHeight = 1.7f;
        [Tooltip("큐브 앞뒤 두께 = cube_width × 이 값. 얇게 해서 바라보는 방향이 보이게 한다.")]
        public float depthRatio = 0.5f;

        [Header("조선: 보통 · 선택 · 패주 · 시체")]
        public Color joseonColor = new Color(0.2f, 0.35f, 0.95f);
        public Color joseonSelectedColor = new Color(0.55f, 0.85f, 1f);
        public Color joseonRoutingColor = new Color(0.62f, 0.66f, 0.8f);
        public Color joseonCorpseColor = new Color(0.08f, 0.1f, 0.25f);

        [Header("일본: 보통 · 선택 · 패주 · 시체")]
        public Color japanColor = new Color(0.85f, 0.2f, 0.2f);
        public Color japanSelectedColor = new Color(1f, 0.6f, 0.45f);
        public Color japanRoutingColor = new Color(0.82f, 0.64f, 0.62f);
        public Color japanCorpseColor = new Color(0.25f, 0.06f, 0.06f);

        BattleSim sim;
        SimClock clock;
        Material material;
        Mesh mesh;
        Matrix4x4[] matrices;
        Matrix4x4[] corpseMatrices;
        Bounds worldBounds;
        MaterialPropertyBlock[] props;   // [진영 × 4 + 표시 종류]
        UnitSelection selection;

        public void Init(BattleSim sim, SimClock clock, Material material, Bounds worldBounds)
        {
            this.sim = sim;
            this.clock = clock;
            this.material = material;
            this.worldBounds = worldBounds;
            mesh = CubeMeshFactory.Create();
            matrices = new Matrix4x4[sim.Soldiers.Capacity];
            corpseMatrices = new Matrix4x4[sim.Soldiers.Capacity];

            props = new MaterialPropertyBlock[Faction.Count * StyleCount];
            SetProps(Faction.Joseon, joseonColor, joseonSelectedColor, joseonRoutingColor, joseonCorpseColor);
            SetProps(Faction.Japan, japanColor, japanSelectedColor, japanRoutingColor, japanCorpseColor);
        }

        void SetProps(int faction, Color normal, Color selected, Color routing, Color corpse)
        {
            int baseColor = Shader.PropertyToID("_BaseColor");
            Color[] colors = { normal, selected, routing, corpse };
            for (int k = 0; k < StyleCount; k++)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor(baseColor, colors[k]);
                props[faction * StyleCount + k] = block;
            }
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
                float depth = type.CubeWidth * depthRatio;
                var scale = new Vector3(type.CubeWidth, soldierHeight, depth);
                var corpseScale = new Vector3(type.CubeWidth, depth, soldierHeight);   // 앞으로 쓰러진 모양
                float y = soldierHeight * 0.5f;

                int first = units.FirstSoldier[u];
                int end = first + units.SoldierCount[u];
                int n = 0, dead = 0;
                for (int i = first; i < end; i++)
                {
                    if (s.Alive[i])
                    {
                        float x = s.PrevX[i] + (s.PosX[i] - s.PrevX[i]) * a;
                        float z = s.PrevZ[i] + (s.PosZ[i] - s.PrevZ[i]) * a;
                        float h = s.PrevHeading[i] + FormationMath.WrapAngle(s.Heading[i] - s.PrevHeading[i]) * a;
                        matrices[first + n] = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, h * Mathf.Rad2Deg, 0f), scale);
                        n++;
                    }
                    else if (s.Dead[i])
                    {
                        // 쓰러진 자리에 그대로 둔다. 몸 중심을 바라보던 방향으로 반쯤 옮겨 눕힌다.
                        float h = s.Heading[i];
                        float half = soldierHeight * 0.5f;
                        float cx = s.PosX[i] + Mathf.Sin(h) * half;
                        float cz = s.PosZ[i] + Mathf.Cos(h) * half;
                        corpseMatrices[first + dead] = Matrix4x4.TRS(new Vector3(cx, depth * 0.5f, cz), Quaternion.Euler(0f, h * Mathf.Rad2Deg, 0f), corpseScale);
                        dead++;
                    }
                }

                int faction = units.FactionOf[u];
                if (n > 0) Draw(matrices, first, n, props[faction * StyleCount + StyleFor(u)], true);
                if (dead > 0) Draw(corpseMatrices, first, dead, props[faction * StyleCount + StyleCorpse], false);
            }
        }

        void Draw(Matrix4x4[] source, int offset, int count, MaterialPropertyBlock block, bool shadows)
        {
            var rp = new RenderParams(material)
            {
                worldBounds = worldBounds,
                matProps = block,
                shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
            };
            for (int start = 0; start < count; start += MaxPerCall)
            {
                int c = count - start < MaxPerCall ? count - start : MaxPerCall;
                Graphics.RenderMeshInstanced(rp, mesh, 0, source, c, offset + start);
            }
        }

        int StyleFor(int unit)
        {
            if (selection != null && selection.IsSelected(unit)) return StyleSelected;
            if (sim.Units.Status[unit] == UnitStatus.Routing) return StyleRouting;
            return StyleNormal;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
