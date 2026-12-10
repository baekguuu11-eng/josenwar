using System.Globalization;
using System.IO;
using JoseonWar.Data;
using JoseonWar.DebugTools;
using JoseonWar.Sim;
using UnityEngine;

namespace JoseonWar.Core
{
    /// <summary>
    /// 전투 씬의 시작점.
    /// 1) StreamingAssets/Data의 CSV를 읽고 검증한다. 오류가 있으면 오류 목록을 남기고 전투를 시작하지 않는다.
    /// 2) 시뮬레이션(BattleSim)과 고정 틱 시계(SimClock)를 만들고 테스트 부대를 맵 중앙에 둔다.
    /// 3) 매 프레임 시계가 허락한 만큼 틱을 돌린다.
    /// </summary>
    public class BattleBootstrap : MonoBehaviour
    {
        [Tooltip("M1 테스트 부대(units.csv의 unit_id). 확정 규칙의 테스트 편성에서 조선 살수.")]
        public string testUnitId = "joseon_salsu";

        [Tooltip("전투 시드. 같은 시드면 병사 개인차가 매번 같다.")]
        public int battleSeed = 1;

        public GameData Data { get; private set; }
        public int TestUnitType { get; private set; } = -1;
        public BattleSim Sim { get; private set; }
        public SimClock Clock { get; private set; }

        void Awake()
        {
            var errors = new DataErrors();
            string folder = Path.Combine(Application.streamingAssetsPath, "Data");
            GameData data = GameDataLoader.Load(folder, errors);

            int testType = -1;
            if (data != null)
            {
                testType = data.Units.IndexOf(testUnitId);
                if (testType < 0)
                    errors.Add("BattleBootstrap: 테스트 부대 '" + testUnitId + "'가 units.csv에 없습니다(Inspector의 Test Unit Id 확인)");
            }

            if (errors.Count > 0)
            {
                Debug.LogError(errors.ToReport(), this);
                enabled = false;
                return;
            }

            Data = data;
            TestUnitType = testType;

            UnitType u = data.Units[testType];
            CultureInfo ci = CultureInfo.InvariantCulture;
            Debug.Log(string.Format(ci,
                "데이터 로드 완료: units {0}종, globals {1}개 | 테스트 부대 {2} {3}명, 간격 {4}/{5}/{6}m, 최대 {7}줄, 걷기 {8}m/s | 틱 {9}Hz",
                data.Units.Count, data.Globals.Count,
                u.UnitId, u.Count, u.GapMin, u.GapBase, u.GapMax, u.MaxRows, u.WalkSpeed,
                data.Globals.Get("sim_tick_hz")), this);

            // 시뮬레이션 준비(여기서만 할당한다)
            Clock = new SimClock(data.Globals.Get("sim_tick_hz"), data.Globals.GetInt("ticks_per_frame_max"));
            Sim = new BattleSim(data, 1, (uint)battleSeed);
            float cx = data.Globals.Get("proto_map_width") * 0.5f;
            float cz = data.Globals.Get("proto_map_height") * 0.5f;
            Sim.AddUnit(testType, cx, cz, 0f);

            gameObject.AddComponent<SimDebugOverlay>();
        }

        void Update()
        {
            // 일시정지·배속은 이후 단계에서 시계에 넣는다. 지금은 실제 시간 그대로.
            int ticks = Clock.Advance(Time.unscaledDeltaTime);
            for (int i = 0; i < ticks; i++) Sim.Tick();
        }
    }
}
