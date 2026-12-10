using System.Globalization;
using JoseonWar.Core;
using JoseonWar.Sim;
using UnityEngine;

namespace JoseonWar.DebugTools
{
    /// <summary>
    /// 임시 디버그 글씨(왼쪽 위). 실제 틱 횟수/초, 버린 틱, 병사 수, 화면 fps, 0번 병사의 개인차를 보여 준다.
    /// 글은 1초에 한 번만 다시 만든다. 정식 F1 디버그 창은 체크리스트 8단계에서 만든다.
    /// </summary>
    public class SimDebugOverlay : MonoBehaviour
    {
        BattleBootstrap battle;
        GUIStyle style;
        string text = "";

        float windowStart;
        long windowStartTick;
        int windowFrames;

        void Start()
        {
            battle = GetComponent<BattleBootstrap>();
            windowStart = Time.unscaledTime;
        }

        void Update()
        {
            if (battle == null || battle.Sim == null) return;
            windowFrames++;

            float elapsed = Time.unscaledTime - windowStart;
            if (elapsed < 1f) return;

            BattleSim sim = battle.Sim;
            SimClock clock = battle.Clock;
            float ticksPerSec = (sim.TickCount - windowStartTick) / elapsed;
            float fps = windowFrames / elapsed;

            SoldierArrays s = sim.Soldiers;
            text = string.Format(CultureInfo.InvariantCulture,
                "[임시 디버그]\n틱 {0:0.0}/초 (목표 {1:0}Hz, 프레임당 최대 {2}) | 누적 틱 {3} | 버린 틱 {4}\n부대 {5} | 병사 {6} | 화면 {7:0}fps\n0번 병사 개인차: 속도 ×{8:0.000}, 출발 지연 {9:0.00}초, 슬롯 오차 ({10:+0.00;-0.00}, {11:+0.00;-0.00})m",
                ticksPerSec, clock.TickHz, clock.MaxTicksPerFrame, sim.TickCount, clock.DroppedTicks,
                sim.Units.Count, s.Count, fps,
                s.SpeedMul[0], s.StartDelay[0], s.SlotOffX[0], s.SlotOffZ[0]);

            windowStart = Time.unscaledTime;
            windowStartTick = sim.TickCount;
            windowFrames = 0;
        }

        void OnGUI()
        {
            if (text.Length == 0) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 18 };
                style.normal.textColor = Color.white;
            }
            GUI.Label(new Rect(12, 10, 900, 120), text, style);
        }
    }
}
