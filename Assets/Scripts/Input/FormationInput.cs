using System.Globalization;
using JoseonWar.Data;
using JoseonWar.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JoseonWar.Controls
{
    /// <summary>
    /// 선택된 부대에 우클릭 명령을 내린다(새 Input System). 선택된 부대가 없으면 우클릭은 UnitSelection의 박스 선택이 된다.
    /// - 적 부대 위 우클릭: 공격 이동(엑셀 '명령·조작'). 선택 부대 중 그 적과 다른 진영인 부대만 받는다.
    /// - 우클릭(드래그 폭 ≤ drag_click_max_width): 지금 대형을 유지하고 그 지점으로 방향을 바꿔 이동.
    /// - 우클릭 드래그: 누른 지점→놓은 지점이 앞줄 선. 끄는 동안 미리보기, 놓으면 그 대형으로 이동.
    /// 패주·재집결 중인 부대는 명령을 받지 않는다(엑셀 3장 '패주 중 명령').
    /// 여러 부대가 선택되면 지금은 모두 같은 대형 명령을 받는다.
    /// 박스를 선택 부대 폭 비율로 나누는 규칙(엑셀 3장 '다중 선택 이동', 제안)은 아직 넣지 않았다.
    /// </summary>
    public class FormationInput : MonoBehaviour
    {
        BattleSim sim;
        UnitSelection selection;
        float mapWidth;
        float mapHeight;
        float clickMaxWidth;
        Camera cam;

        bool pressing;
        bool startInMap;
        Vector2 pressScreen;
        float ax, az, bx, bz;
        bool endValid;

        /// <summary>미리보기를 그릴 부대(선택된 첫 부대).</summary>
        public int PreviewUnit { get; private set; } = -1;
        public bool PreviewVisible { get; private set; }
        public FormationPlan Preview { get; private set; }

        /// <summary>마지막으로 내린 명령 요약(디버그 글씨용). 명령 때만 만든다.</summary>
        public string LastOrder { get; private set; } = "없음";

        public void Init(BattleSim sim, UnitSelection selection, float mapWidth, float mapHeight, float clickMaxWidth)
        {
            this.sim = sim;
            this.selection = selection;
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
                // 선택된 부대가 없으면 우클릭을 무시한다
                PreviewUnit = selection.FirstSelected();
                pressing = PreviewUnit >= 0 && PickMath.TryGround(cam, screen, out ax, out az);
                startInMap = pressing && InMap(ax, az);
                pressScreen = screen;
                bx = ax;
                bz = az;
                endValid = startInMap;
            }

            if (!pressing)
            {
                PreviewVisible = false;
                return;
            }

            if (PickMath.TryGround(cam, screen, out float x, out float z))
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
            PreviewVisible = isDrag && sim.Units.AliveCount[PreviewUnit] > 0;
            if (PreviewVisible) Preview = DragPlan(PreviewUnit);

            if (mouse.rightButton.wasReleasedThisFrame)
            {
                pressing = false;
                PreviewVisible = false;
                int enemy = isDrag ? -1 : selection.PickUnit(pressScreen);
                if (enemy >= 0 && sim.Units.AliveCount[enemy] == 0) enemy = -1;

                int issued = 0, refused = 0;
                for (int u = 0; u < sim.Units.Count; u++)
                {
                    if (!selection.IsSelected(u) || sim.Units.AliveCount[u] == 0) continue;
                    if (!sim.CanCommand(u))
                    {
                        refused++;
                        continue;
                    }
                    if (enemy >= 0 && sim.Units.FactionOf[enemy] != sim.Units.FactionOf[u])
                    {
                        sim.OrderAttack(u, enemy);
                        issued++;
                    }
                    else if (isDrag)
                    {
                        if (Issue(u, DragPlan(u), "드래그")) issued++;
                    }
                    else if (startInMap)
                    {
                        if (Issue(u, ClickPlan(u), "클릭")) issued++;
                    }
                }

                if (enemy >= 0 && issued > 0 && sim.Units.FactionOf[enemy] != sim.Units.FactionOf[PreviewUnit])
                    LastOrder = "공격: " + sim.TypeOf(enemy).UnitId + " (" + issued + "개 부대)";
                if (refused > 0 && issued == 0) LastOrder = "명령 불가(패주·재집결 중)";
            }
        }

        FormationPlan DragPlan(int unit)
        {
            UnitType type = sim.TypeOf(unit);
            FormationPlan plan = FormationPlanner.FromDrag(ax, az, bx, bz, type, sim.Units.AliveCount[unit]);
            if (!startInMap || !endValid) plan.Status = FormationPlan.StatusInvalid;
            return plan;
        }

        FormationPlan ClickPlan(int unit)
        {
            UnitArrays units = sim.Units;
            return FormationPlanner.FromClick(ax, az, units.CenterX[unit], units.CenterZ[unit], units.Heading[unit],
                units.Columns[unit], units.Gap[unit], units.AliveCount[unit]);
        }

        bool Issue(int unit, FormationPlan plan, string kind)
        {
            if (plan.Status == FormationPlan.StatusInvalid)
            {
                LastOrder = kind + ": 불가(맵 밖)";
                return false;
            }
            sim.OrderMove(unit, plan);
            LastOrder = string.Format(CultureInfo.InvariantCulture, "{0}: {1}열 × {2}줄, 간격 {3:0.00}m{4}",
                kind, plan.Columns, plan.Rows, plan.Gap, plan.Status == FormationPlan.StatusAdjusted ? " (보정됨)" : "");
            return true;
        }

        bool InMap(float x, float z)
        {
            return x >= 0f && x <= mapWidth && z >= 0f && z <= mapHeight;
        }
    }
}
