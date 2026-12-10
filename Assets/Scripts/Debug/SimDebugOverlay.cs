using System.Globalization;
using JoseonWar.Controls;
using JoseonWar.Core;
using JoseonWar.Sim;
using UnityEngine;

namespace JoseonWar.DebugTools
{
    /// <summary>
    /// 임시 디버그 글씨(왼쪽 위). 틱 횟수/초, 버린 틱, 병사 수, 화면 fps, 병사 상태 수, 마지막 명령을 보여 준다.
    /// 글은 0.5초에 한 번만 다시 만든다. 정식 F1 디버그 창은 체크리스트 8단계에서 만든다.
    /// </summary>
    public class SimDebugOverlay : MonoBehaviour
    {
        const float RefreshSeconds = 0.5f;

        BattleBootstrap battle;
        FormationInput input;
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
                "마지막 명령: {13}\n" +
                "우클릭 = 이동(대형 유지) | 우클릭 드래그 = 대형 지정(초록 정상 · 노랑 보정 · 빨강 불가)",
                ticksPerSec, clock.TickHz, clock.MaxTicksPerFrame, sim.TickCount, clock.DroppedTicks, fps,
                sim.Units.Count, s.Count,
                stateCounts[SoldierState.Idle], stateCounts[SoldierState.Waiting], stateCounts[SoldierState.Moving],
                stateCounts[SoldierState.Arrived], stateCounts[SoldierState.Settling],
                input != null ? input.LastOrder : "-");

            windowStart = Time.unscaledTime;
            windowStartTick = sim.TickCount;
            windowFrames = 0;
        }

        void OnGUI()
        {
            if (text.Length == 0) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 17 };
                style.normal.textColor = Color.white;
            }
            GUI.Box(new Rect(6, 6, 860, 122), GUIContent.none);
            GUI.Label(new Rect(14, 10, 850, 120), text, style);
        }
    }
}
