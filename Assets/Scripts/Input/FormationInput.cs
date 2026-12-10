using System.Globalization;
using JoseonWar.Data;
using JoseonWar.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JoseonWar.Controls
{
    /// <summary>
    /// 우클릭 이동 명령(새 Input System).
    /// - 우클릭(드래그 폭 ≤ drag_click_max_width): 지금 대형을 유지하고 그 지점으로 방향을 바꿔 이동.
    /// - 우클릭 드래그: 누른 지점→놓은 지점이 앞줄 선. 끄는 동안 미리보기, 놓으면 그 대형으로 이동.
    /// 바닥 지점은 카메라 광선과 y=0 평면의 교점을 수학으로 구한다(Physics 레이캐스트 미사용).
    /// M1은 부대가 하나라서 그 부대가 항상 선택된 것으로 본다.
    /// </summary>
    public class FormationInput : MonoBehaviour
    {
        BattleSim sim;
        float mapWidth;
        float mapHeight;
        float clickMaxWidth;
        Camera cam;

        bool pressing;
        bool startInMap;
        float ax, az, bx, bz;
        bool endValid;

        public int Unit { get; private set; }
        public bool PreviewVisible { get; private set; }
        public FormationPlan Preview { get; private set; }

        /// <summary>마지막으로 내린 명령 요약(디버그 글씨용). 명령 때만 만든다.</summary>
        public string LastOrder { get; private set; } = "없음";

        public void Init(BattleSim sim, int unit, float mapWidth, float mapHeight, float clickMaxWidth)
        {
            this.sim = sim;
            Unit = unit;
            this.mapWidth = mapWidth;
            this.mapHeight = mapHeight;
            this.clickMaxWidth = clickMaxWidth;
        }

        void Update()
        {
            Mouse mouse = Mouse.current;
            if (sim == null || mouse == null) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            Vector2 screen = mouse.position.ReadValue();

            if (mouse.rightButton.wasPressedThisFrame)
            {
                pressing = TryGround(screen, out ax, out az);
                startInMap = pressing && InMap(ax, az);
                bx = ax;
                bz = az;
                endValid = startInMap;
            }

            if (!pressing)
            {
                PreviewVisible = false;
                return;
            }

            if (TryGround(screen, out float x, out float z))
            {
                bx = x;
                bz = z;
                endValid = InMap(x, z);
            }
            else
            {
                endValid = false;
            }

            float dx = bx - ax, dz = bz - az;
            bool isDrag = dx * dx + dz * dz > clickMaxWidth * clickMaxWidth;
            PreviewVisible = isDrag;
            if (isDrag)
            {
                UnitType type = sim.TypeOf(Unit);
                FormationPlan plan = FormationPlanner.FromDrag(ax, az, bx, bz, type, sim.Units.SoldierCount[Unit]);
                if (!startInMap || !endValid) plan.Status = FormationPlan.StatusInvalid;
                Preview = plan;
            }

            if (mouse.rightButton.wasReleasedThisFrame)
            {
                pressing = false;
                PreviewVisible = false;
                if (isDrag) Issue(Preview, "드래그");
                else if (startInMap) Issue(ClickPlan(), "클릭");
            }
        }

        FormationPlan ClickPlan()
        {
            UnitArrays units = sim.Units;
            return FormationPlanner.FromClick(ax, az, units.CenterX[Unit], units.CenterZ[Unit], units.Heading[Unit],
                units.Columns[Unit], units.Gap[Unit], units.SoldierCount[Unit]);
        }

        void Issue(FormationPlan plan, string kind)
        {
            if (plan.Status == FormationPlan.StatusInvalid)
            {
                LastOrder = kind + ": 불가(맵 밖)";
                return;
            }
            sim.OrderMove(Unit, plan);
            LastOrder = string.Format(CultureInfo.InvariantCulture, "{0}: {1}열 × {2}줄, 간격 {3:0.00}m{4}",
                kind, plan.Columns, plan.Rows, plan.Gap, plan.Status == FormationPlan.StatusAdjusted ? " (보정됨)" : "");
        }

        bool TryGround(Vector2 screen, out float x, out float z)
        {
            Ray ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            x = z = 0f;
            if (ray.direction.y > -0.0001f) return false;   // 하늘을 가리킴
            float t = -ray.origin.y / ray.direction.y;
            x = ray.origin.x + ray.direction.x * t;
            z = ray.origin.z + ray.direction.z * t;
            return true;
        }

        bool InMap(float x, float z)
        {
            return x >= 0f && x <= mapWidth && z >= 0f && z <= mapHeight;
        }
    }
}
