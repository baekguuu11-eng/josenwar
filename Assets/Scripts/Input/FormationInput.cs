using System.Globalization;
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
    /// 여러 부대를 선택하면 한 대형에 겹치지 않고 옆으로 나란히 선다(엑셀 3장 '다중 선택 이동', 확정 v5.7, GroupPlanner).
    /// 패주·재집결 중인 부대는 명령을 받지 않는다(엑셀 3장 '패주 중 명령').
    /// </summary>
    public class FormationInput : MonoBehaviour
    {
        BattleSim sim;
        UnitSelection selection;
        GroupPlanner group;
        float mapWidth;
        float mapHeight;
        float clickMaxWidth;
        Camera cam;

        bool pressing;
        bool startInMap;
        Vector2 pressScreen;
        float ax, az, bx, bz;
        bool endValid;

        // 명령을 받을 부대 목록과 부대별 대형(준비 때 최대 크기로 확보)
        int[] cmdUnits;
        FormationPlan[] plans;
        int cmdCount;

        /// <summary>미리보기를 그리는 중인지(우클릭 드래그 중).</summary>
        public bool PreviewVisible { get; private set; }
        /// <summary>미리보기 대형 수(선택 부대 중 명령 가능한 부대 수).</summary>
        public int PreviewCount => PreviewVisible ? cmdCount : 0;
        public int PreviewUnitAt(int k) => cmdUnits[k];
        public FormationPlan PreviewPlanAt(int k) => plans[k];

        /// <summary>마지막으로 내린 명령 요약(디버그 글씨용). 명령 때만 만든다.</summary>
        public string LastOrder { get; private set; } = "없음";

        public void Init(BattleSim sim, UnitSelection selection, float mapWidth, float mapHeight, float clickMaxWidth)
        {
            this.sim = sim;
            this.selection = selection;
            this.mapWidth = mapWidth;
            this.mapHeight = mapHeight;
            this.clickMaxWidth = clickMaxWidth;
            group = new GroupPlanner(sim);
            cmdUnits = new int[sim.Units.Capacity];
            plans = new FormationPlan[sim.Units.Capacity];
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
                // 선택된 부대가 없으면 우클릭을 무시한다(박스 선택은 UnitSelection이 한다)
                pressing = selection.SelectedCount > 0 && PickMath.TryGround(cam, screen, out ax, out az);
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
            int refused = CollectUnits();
            PreviewVisible = isDrag && cmdCount > 0;
            if (PreviewVisible) BuildDragPlans();

            if (!mouse.rightButton.wasReleasedThisFrame) return;

            pressing = false;
            PreviewVisible = false;
            if (cmdCount == 0)
            {
                if (refused > 0) LastOrder = "명령 불가(패주·재집결 중)";
                return;
            }

            // 적 부대 위 클릭 = 공격
            int enemy = isDrag ? -1 : selection.PickUnit(pressScreen);
            if (enemy >= 0 && sim.Units.AliveCount[enemy] > 0)
            {
                int attackers = 0;
                for (int k = 0; k < cmdCount; k++)
                {
                    int u = cmdUnits[k];
                    if (sim.Units.FactionOf[enemy] == sim.Units.FactionOf[u]) continue;
                    sim.OrderAttack(u, enemy);
                    attackers++;
                }
                if (attackers > 0)
                {
                    LastOrder = "공격: " + sim.TypeOf(enemy).UnitId + " (" + attackers + "개 부대)";
                    return;
                }
            }

            if (isDrag)
            {
                BuildDragPlans();
                Issue("드래그");
            }
            else if (startInMap)
            {
                group.FromClick(cmdUnits, cmdCount, ax, az, plans);
                for (int k = 0; k < cmdCount; k++)
                    if (!InMap(plans[k].CenterX, plans[k].CenterZ)) plans[k].Status = FormationPlan.StatusInvalid;
                Issue("클릭");
            }
        }

        // 선택 부대 중 명령 가능한 부대를 모은다. 돌려주는 값 = 패주·재집결 중이라 뺀 부대 수.
        int CollectUnits()
        {
            cmdCount = 0;
            int refused = 0;
            for (int u = 0; u < sim.Units.Count; u++)
            {
                if (!selection.IsSelected(u) || sim.Units.AliveCount[u] == 0) continue;
                if (!sim.CanCommand(u))
                {
                    refused++;
                    continue;
                }
                cmdUnits[cmdCount++] = u;
            }
            return refused;
        }

        void BuildDragPlans()
        {
            group.FromDrag(cmdUnits, cmdCount, ax, az, bx, bz, plans);
            bool invalid = !startInMap || !endValid;
            for (int k = 0; k < cmdCount; k++)
                if (invalid || !InMap(plans[k].CenterX, plans[k].CenterZ)) plans[k].Status = FormationPlan.StatusInvalid;
        }

        void Issue(string kind)
        {
            int issued = 0, adjusted = 0;
            for (int k = 0; k < cmdCount; k++)
            {
                if (plans[k].Status == FormationPlan.StatusInvalid)
                {
                    LastOrder = kind + ": 불가(맵 밖)";
                    return;   // 하나라도 맵 밖이면 무리 전체를 취소한다
                }
            }
            for (int k = 0; k < cmdCount; k++)
            {
                sim.OrderMove(cmdUnits[k], plans[k]);
                issued++;
                if (plans[k].Status == FormationPlan.StatusAdjusted) adjusted++;
            }
            FormationPlan p = plans[0];
            LastOrder = issued == 1
                ? string.Format(CultureInfo.InvariantCulture, "{0}: {1}열 × {2}줄, 간격 {3:0.00}m{4}",
                    kind, p.Columns, p.Rows, p.Gap, adjusted > 0 ? " (보정됨)" : "")
                : string.Format(CultureInfo.InvariantCulture, "{0}: {1}개 부대 나란히{2}", kind, issued, adjusted > 0 ? " (일부 보정됨)" : "");
        }

        bool InMap(float x, float z)
        {
            return x >= 0f && x <= mapWidth && z >= 0f && z <= mapHeight;
        }
    }
}
