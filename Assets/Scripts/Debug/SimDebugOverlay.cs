using System.Globalization;
using System.Text;
using JoseonWar.Controls;
using JoseonWar.Core;
using JoseonWar.Sim;
using UnityEngine;

namespace JoseonWar.DebugTools
{
    /// <summary>
    /// 임시 디버그 글씨(왼쪽 위). 틱, 병사 상태 수, 부대별 인원·사기·스태미나, 마지막 명령, 조작법, 승패를 보여 준다.
    /// 글은 0.5초에 한 번만 다시 만든다(틱 밖). 정식 F1 디버그 창은 체크리스트 8단계에서 만든다.
    /// </summary>
    public class SimDebugOverlay : MonoBehaviour
    {
        const float RefreshSeconds = 0.5f;
        const float LineHeight = 22f;

        BattleBootstrap battle;
        FormationInput input;
        UnitSelection selection;
        GUIStyle style;
        GUIStyle bannerStyle;
        string text = "";
        string banner = "";
        int lineCount;
        readonly int[] stateCounts = new int[SoldierState.Count];
        readonly StringBuilder sb = new StringBuilder(2048);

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
            CultureInfo ci = CultureInfo.InvariantCulture;

            SoldierArrays s = sim.Soldiers;
            for (int k = 0; k < stateCounts.Length; k++) stateCounts[k] = 0;
            int dead = 0, fled = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (s.Alive[i]) stateCounts[s.State[i]]++;
                else if (s.Dead[i]) dead++;
                else if (s.Fled[i]) fled++;
            }

            sb.Length = 0;
            sb.AppendFormat(ci, "[임시 디버그] 전투 {0:0}초 | 틱 {1:0.0}/초 (목표 {2:0}Hz, 프레임당 최대 {3}) | 버린 틱 {4} | 화면 {5:0}fps\n",
                sim.Time, ticksPerSec, clock.TickHz, clock.MaxTicksPerFrame, clock.DroppedTicks, fps);
            sb.AppendFormat(ci, "병사 {0} | 대기 {1} · 출발 준비 {2} · 이동 {3} · 정돈 {4} · 교전 {5} · 패주 {6} | 전사 {7} · 이탈 {8}\n",
                s.Count, stateCounts[SoldierState.Idle], stateCounts[SoldierState.Waiting], stateCounts[SoldierState.Moving],
                stateCounts[SoldierState.Arrived] + stateCounts[SoldierState.Settling], stateCounts[SoldierState.Fighting],
                stateCounts[SoldierState.Routing], dead, fled);
            lineCount = 2;

            UnitArrays units = sim.Units;
            for (int u = 0; u < units.Count; u++)
            {
                sb.AppendFormat(ci, "{0} {1}: {2}/{3}명 | 사기 {4:0}/{5:0} {6} | 스태미나 {7:0}%{8}\n",
                    units.FactionOf[u] == Faction.Joseon ? "조선" : "일본", sim.TypeOf(u).UnitId,
                    units.AliveCount[u], units.SoldierCount[u], units.Morale[u], units.MoraleMax[u], StageText(sim, u),
                    units.Stamina[u] / sim.TypeOf(u).StaminaMax * 100f,
                    selection != null && selection.IsSelected(u) ? "  ◀ 선택" : "");
                lineCount++;
            }

            sb.Append("마지막 명령: ").Append(input != null ? input.LastOrder : "-").Append('\n');
            sb.Append("선택 전: 좌클릭 = 부대 선택 | 좌클릭·우클릭 드래그 = 박스 선택 | 빈 곳 좌클릭 = 해제, Shift = 추가\n");
            sb.Append("선택 후: 적 부대 우클릭 = 공격 | 우클릭 = 이동(대형 유지) | 우클릭 드래그 = 대형 지정(초록 정상 · 노랑 보정 · 빨강 불가)");
            lineCount += 3;
            text = sb.ToString();

            if (sim.Winner == Faction.None) banner = "";
            else if (sim.Winner == Faction.Draw) banner = string.Format(ci, "무승부 ({0:0}초)", sim.WinTime);
            else banner = string.Format(ci, "{0} 승리 ({1:0}초)", sim.Winner == Faction.Joseon ? "조선" : "일본", sim.WinTime);

            windowStart = Time.unscaledTime;
            windowStartTick = sim.TickCount;
            windowFrames = 0;
        }

        // 엑셀 4장 사기 단계: 안정 / 동요(임계 ~ 임계 + shaken_range) / 패주 / 재집결 / 붕괴(사기 0, 복귀 불가)
        static string StageText(BattleSim sim, int u)
        {
            UnitArrays units = sim.Units;
            if (units.AliveCount[u] == 0) return "전멸·이탈";
            if (units.Status[u] == UnitStatus.Routing) return units.Collapsed[u] ? "붕괴" : "패주";
            if (units.Status[u] == UnitStatus.Regrouping) return "재집결";
            return sim.IsShaken(u) ? "동요" : "안정";
        }

        void OnGUI()
        {
            if (text.Length == 0) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 17 };
                style.normal.textColor = Color.white;
                bannerStyle = new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                bannerStyle.normal.textColor = Color.yellow;
            }
            float h = lineCount * LineHeight + 12f;
            GUI.Box(new Rect(6, 6, 960, h), GUIContent.none);
            GUI.Label(new Rect(14, 10, 950, h), text, style);

            if (banner.Length > 0)
            {
                var rect = new Rect(Screen.width * 0.5f - 300f, 40f, 600f, 70f);
                GUI.Box(rect, GUIContent.none);
                GUI.Label(rect, banner, bannerStyle);
            }
        }
    }
}
