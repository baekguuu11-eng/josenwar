using System.Globalization;
using JoseonWar.Controls;
using JoseonWar.Core;
using JoseonWar.Sim;
using UnityEngine;

namespace JoseonWar.DebugTools
{
    /// <summary>
    /// 임시 디버그 글씨(왼쪽 위). 틱 횟수/초, 버린 틱, 병사 수, 화면 fps, 병사 상태 수, 선택 부대, 마지막 명령, 조작법을 보여 준다.
    /// 글은 0.5초에 한 번만 다시 만든다. 정식 F1 디버그 창은 체크리스트 8단계에서 만든다.
    /// </summary>
    public class SimDebugOverlay : MonoBehaviour
    {
        const float RefreshSeconds = 0.5f;

        BattleBootstrap battle;
        FormationInput input;
        UnitSelection selection;
        GUIStyle style;
        string text = "";
        readonly int[] stateCounts = new int[5];

        float windowStart;
        long windowStartTick;
        int windowFrames;

        void Start()
        {
            battle = GetComponent<BattleBootstrap>();
            input = GetComponent<FormationInput>();
            selection = GetComponent<UnitSelection>();
            windowStart = Time.unscaledTime;
        }

        void Update()
        {
            if (battle == null || battle.Sim == null) return;
            windowFrames++;

            float elapsed = Time.unscaledTime - windowStart;
            if (elapsed < RefreshSeconds) return;

            BattleSim sim = battle.Sim;
            SimClock clock = battle.Clock;
            float ticksPerSec = (sim.TickCount - windowStartTick) / elapsed;
            float fps = windowFrames / elapsed;

            SoldierArrays s = sim.Soldiers;
            for (int k = 0; k < stateCounts.Length; k++) stateCounts[k] = 0;
            for (int i = 0; i < s.Count; i++) if (s.Alive[i]) stateCounts[s.State[i]]++;

            text = string.Format(CultureInfo.InvariantCulture,
                "[임시 디버그]\n" +
                "틱 {0:0.0}/초 (목표 {1:0}Hz, 프레임당 최대 {2}) | 누적 틱 {3} | 버린 틱 {4} | 화면 {5:0}fps\n" +
                "부대 {6} | 병사 {7} | 대기 {8} · 출발 준비 {9} · 이동 {10} · 도착 {11} · 정돈 {12}\n" +
                "선택: {14} | 마지막 명령: {13}\n" +
                "선택 전: 좌클릭 = 부대 선택 | 좌클릭·우클릭 드래그 = 박스 선택 | 빈 곳 좌클릭 = 해제, Shift = 추가\n" +
                "선택 후: 우클릭 = 이동(대형 유지) | 우클릭 드래그 = 대형 지정(초록 정상 · 노랑 보정 · 빨강 불가)",
                ticksPerSec, clock.TickHz, clock.MaxTicksPerFrame, sim.TickCount, clock.DroppedTicks, fps,
                sim.Units.Count, s.Count,
                stateCounts[SoldierState.Idle], stateCounts[SoldierState.Waiting], stateCounts[SoldierState.Moving],
                stateCounts[SoldierState.Arrived], stateCounts[SoldierState.Settling],
                input != null ? input.LastOrder : "-",
                SelectionText(sim));

            windowStart = Time.unscaledTime;
            windowStartTick = sim.TickCount;
            windowFrames = 0;
        }

        string SelectionText(BattleSim sim)
        {
            if (selection == null || selection.SelectedCount == 0) return "없음(좌클릭으로 부대를 선택해야 명령 가능)";
            int u = selection.FirstSelected();
            string first = sim.TypeOf(u).UnitId + " " + sim.Units.SoldierCount[u] + "명";
            return selection.SelectedCount == 1 ? first : first + " 외 " + (selection.SelectedCount - 1) + "개 부대";
        }

        void OnGUI()
        {
            if (text.Length == 0) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 17 };
                style.normal.textColor = Color.white;
            }
            GUI.Box(new Rect(6, 6, 860, 146), GUIContent.none);
            GUI.Label(new Rect(14, 10, 850, 144), text, style);
        }
    }
}
