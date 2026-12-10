using System.Globalization;
using System.IO;
using JoseonWar.Controls;
using JoseonWar.Data;
using JoseonWar.DebugTools;
using JoseonWar.Render;
using JoseonWar.Sim;
using UnityEngine;

namespace JoseonWar.Core
{
    /// <summary>
    /// 전투 씬의 시작점.
    /// 1) StreamingAssets/Data의 CSV를 읽고 검증한다. 오류가 있으면 오류 목록을 남기고 전투를 시작하지 않는다.
    /// 2) 시뮬레이션(BattleSim)과 고정 틱 시계(SimClock)를 만들고 테스트 부대를 맵 중앙에 세운다.
    /// 3) 렌더러·부대 선택(좌클릭)·우클릭 명령·미리보기·디버그 글씨를 붙인다.
    /// 4) 매 프레임 시계가 허락한 만큼 틱을 돌린다.
    /// </summary>
    public class BattleBootstrap : MonoBehaviour
    {
        [Tooltip("M1 테스트 부대(units.csv의 unit_id). 확정 규칙의 테스트 편성에서 조선 살수.")]
        public string testUnitId = "joseon_salsu";

        [Tooltip("전투 시드. 같은 시드면 병사 개인차가 매번 같다.")]
        public int battleSeed = 1;

        [Tooltip("병사 큐브 재질(URP Lit, GPU Instancing 켬). 메뉴 'JoseonWar/M1 씬 만들기'가 연결한다.")]
        public Material soldierMaterial;

        [Tooltip("대형 미리보기 재질(URP Unlit, GPU Instancing 켬). 메뉴 'JoseonWar/M1 씬 만들기'가 연결한다.")]
        public Material previewMaterial;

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
            float mapW = data.Globals.Get("proto_map_width");
            float mapH = data.Globals.Get("proto_map_height");
            Sim.AddUnit(testType, mapW * 0.5f, mapH * 0.5f, 0f);

            // 화면·입력
            var bounds = new Bounds(new Vector3(mapW * 0.5f, 5f, mapH * 0.5f), new Vector3(mapW + 200f, 20f, mapH + 200f));
            var soldierRenderer = gameObject.AddComponent<SoldierRenderer>();
            soldierRenderer.Init(Sim, Clock, MaterialOrFallback(soldierMaterial, "Universal Render Pipeline/Lit"), bounds);
            var selection = gameObject.AddComponent<UnitSelection>();
            selection.Init(Sim, soldierRenderer, data.Globals.Get("box_select_min_px"));
            soldierRenderer.SetSelection(selection);
            var input = gameObject.AddComponent<FormationInput>();
            input.Init(Sim, selection, mapW, mapH, data.Globals.Get("drag_click_max_width"));
            gameObject.AddComponent<FormationPreviewRenderer>().Init(Sim, input, MaterialOrFallback(previewMaterial, "Universal Render Pipeline/Unlit"), bounds);
            gameObject.AddComponent<SimDebugOverlay>();
        }

        void Update()
        {
            // 일시정지·배속은 이후 단계에서 시계에 넣는다. 지금은 실제 시간 그대로.
            int ticks = Clock.Advance(Time.unscaledDeltaTime);
            for (int i = 0; i < ticks; i++) Sim.Tick();
        }

        // 재질이 연결되지 않은 예전 M1 씬에서도 에디터에서는 보이게 한다(빌드에서는 셰이더가 빠질 수 있어 씬을 다시 만들어야 함).
        Material MaterialOrFallback(Material assigned, string shaderName)
        {
            if (assigned != null) return assigned;
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("셰이더 '" + shaderName + "'를 찾을 수 없습니다. 메뉴 'JoseonWar/M1 씬 만들기'로 씬을 다시 만드세요", this);
                return null;
            }
            Debug.LogWarning("재질이 연결되지 않아 임시 재질을 씁니다. 메뉴 'JoseonWar/M1 씬 만들기'로 씬을 다시 만들면 연결됩니다", this);
            return new Material(shader) { enableInstancing = true };
        }
    }
}
