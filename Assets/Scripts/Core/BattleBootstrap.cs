using System.Globalization;
using System.IO;
using JoseonWar.Data;
using UnityEngine;

namespace JoseonWar.Core
{
    /// <summary>
    /// 전투 씬의 시작점. M1 1단계: StreamingAssets/Data의 CSV를 읽고 검증해 결과를 Console에 한 줄로 알린다.
    /// 데이터에 오류가 있으면 오류 목록을 남기고 전투를 시작하지 않는다.
    /// </summary>
    public class BattleBootstrap : MonoBehaviour
    {
        [Tooltip("M1 테스트 부대(units.csv의 unit_id). 확정 규칙의 테스트 편성에서 조선 살수.")]
        public string testUnitId = "joseon_salsu";

        public GameData Data { get; private set; }
        public int TestUnitType { get; private set; } = -1;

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
        }
    }
}
