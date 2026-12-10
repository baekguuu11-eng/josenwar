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
    /// 2) 시뮬레이션(BattleSim)과 고정 틱 시계(SimClock)를 만들고 양측 테스트 부대를 proto_start_dist만큼 떨어뜨려 마주 세운다.
    ///    조선은 맵 남쪽에서 북쪽(+z)을, 일본은 북쪽에서 남쪽을 바라본다. 같은 편 부대는 옆으로 나란히(부대 사이 = 최대 간격).
    /// 3) 렌더러·부대 선택·우클릭 명령·미리보기·디버그 글씨를 붙이고 카메라를 조선군 뒤에 둔다.
    /// 4) 매 프레임 시계가 허락한 만큼 틱을 돌린다.
    /// 적 AI는 체크리스트 9단계에서 넣는다. 그 전까지는 양측 부대를 모두 직접 선택해 움직일 수 있다.
    /// </summary>
    public class BattleBootstrap : MonoBehaviour
    {
        [Tooltip("조선 테스트 편성(units.csv의 unit_id). 확정 규칙의 테스트 편성에서 조선 살수.")]
        public string[] joseonUnits = { "joseon_salsu", "joseon_salsu" };

        [Tooltip("일본 테스트 편성(units.csv의 unit_id). 확정 규칙의 테스트 편성에서 일본 장창대.")]
        public string[] japanUnits = { "japan_ashigaru_spear", "japan_ashigaru_spear" };

        [Tooltip("전투 시드. 같은 시드와 같은 명령이면 결과가 매번 같다.")]
        public int battleSeed = 1;

        [Tooltip("병사 큐브 재질(URP Lit, GPU Instancing 켬). 메뉴 'JoseonWar/M1 씬 만들기'가 연결한다.")]
        public Material soldierMaterial;

        [Tooltip("대형 미리보기 재질(URP Unlit, GPU Instancing 켬). 메뉴 'JoseonWar/M1 씬 만들기'가 연결한다.")]
        public Material previewMaterial;

        [Header("시작 카메라(화면 전용)")]
        [Tooltip("시작할 때 카메라 높이(m).")]
        public float cameraStartHeight = 60f;

        public GameData Data { get; private set; }
        public SimConfig Config { get; private set; }
        public BattleSim Sim { get; private set; }
        public SimClock Clock { get; private set; }

        void Awake()
        {
            var errors = new DataErrors();
            string folder = Path.Combine(Application.streamingAssetsPath, "Data");
            GameData data = GameDataLoader.Load(folder, errors);

            SimConfig config = null;
            float clickMax = 0f, boxMinPx = 0f;
            int[] joseonTypes = null, japanTypes = null;
            if (data != null)
            {
                config = SimConfig.Create(data.Globals, errors);
                clickMax = data.Globals.Read("drag_click_max_width", 0f, 50f, errors);
                boxMinPx = data.Globals.Read("box_select_min_px", 1f, 100f, errors);
                joseonTypes = ResolveUnits(data, joseonUnits, "joseon", "Joseon Units", errors);
                japanTypes = ResolveUnits(data, japanUnits, "japan", "Japan Units", errors);
            }

            if (errors.Count > 0)
            {
                Debug.LogError(errors.ToReport(), this);
                enabled = false;
                return;
            }

            Data = data;
            Config = config;
            SimSettings simSet = config.Sim;
            float mapW = simSet.MapWidth, mapH = simSet.MapHeight;

            // 시뮬레이션 준비(여기서만 할당한다)
            Clock = new SimClock(simSet.TickHz, simSet.TicksPerFrameMax);
            Sim = new BattleSim(data, config, joseonTypes.Length + japanTypes.Length, (uint)battleSeed);
            float half = simSet.StartDistance * 0.5f;
            float joseonZ = mapH * 0.5f - half, japanZ = mapH * 0.5f + half;
            PlaceLine(joseonTypes, mapW * 0.5f, joseonZ, 0f);
            PlaceLine(japanTypes, mapW * 0.5f, japanZ, Mathf.PI);

            CultureInfo ci = CultureInfo.InvariantCulture;
            Debug.Log(string.Format(ci,
                "데이터 로드 완료: units {0}종, globals {1}개 | 조선 {2}개 부대, 일본 {3}개 부대, 병사 {4}명, 시작 거리 {5}m | 틱 {6}Hz",
                data.Units.Count, data.Globals.Count, joseonTypes.Length, japanTypes.Length, Sim.Soldiers.Count,
                simSet.StartDistance, simSet.TickHz), this);

            // 화면·입력
            var bounds = new Bounds(new Vector3(mapW * 0.5f, 5f, mapH * 0.5f), new Vector3(mapW + 200f, 20f, mapH + 200f));
            var soldierRenderer = gameObject.AddComponent<SoldierRenderer>();
            soldierRenderer.Init(Sim, Clock, MaterialOrFallback(soldierMaterial, "Universal Render Pipeline/Lit"), bounds);
            var selection = gameObject.AddComponent<UnitSelection>();
            selection.Init(Sim, soldierRenderer, boxMinPx);
            soldierRenderer.SetSelection(selection);
            var input = gameObject.AddComponent<FormationInput>();
            input.Init(Sim, selection, mapW, mapH, clickMax);
            gameObject.AddComponent<FormationPreviewRenderer>().Init(Sim, input, MaterialOrFallback(previewMaterial, "Universal Render Pipeline/Unlit"), bounds);
            gameObject.AddComponent<SimDebugOverlay>();

            // 카메라: 조선군 바로 뒤에서 적 쪽(+z)을 바라본다
            Camera cam = Camera.main;
            RtsCameraController rts = cam != null ? cam.GetComponent<RtsCameraController>() : null;
            if (rts != null) rts.FocusOn(new Vector3(mapW * 0.5f, 0f, joseonZ + cameraStartHeight * 0.5f), cameraStartHeight, 0f);
        }

        void Update()
        {
            // 일시정지·배속은 이후 단계에서 시계에 넣는다. 지금은 실제 시간 그대로.
            int ticks = Clock.Advance(Time.unscaledDeltaTime);
            for (int i = 0; i < ticks; i++) Sim.Tick();
        }

        // Inspector의 unit_id 목록을 종류 번호로 바꾸고, 진영이 맞는지 검사한다.
        static int[] ResolveUnits(GameData data, string[] ids, string faction, string fieldName, DataErrors errors)
        {
            if (ids == null || ids.Length == 0)
            {
                errors.Add("BattleBootstrap: " + fieldName + "가 비어 있습니다(Inspector에서 부대를 하나 이상 넣으세요)");
                return new int[0];
            }
            var result = new int[ids.Length];
            for (int k = 0; k < ids.Length; k++)
            {
                result[k] = data.Units.IndexOf(ids[k]);
                if (result[k] < 0)
                    errors.Add("BattleBootstrap: " + fieldName + "의 '" + ids[k] + "'가 units.csv에 없습니다");
                else if (data.Units[result[k]].Faction != faction)
                    errors.Add("BattleBootstrap: " + fieldName + "의 '" + ids[k] + "'는 " + faction + " 진영 부대가 아닙니다");
            }
            return result;
        }

        // 같은 편 부대를 옆으로 나란히 세운다. 부대 폭 = 시작 대형 칸 수 × 기본 간격, 부대 사이 = 최대 간격.
        void PlaceLine(int[] types, float centerX, float z, float heading)
        {
            int rows = Config.Move.DeployDefaultRows;
            float total = 0f;
            for (int k = 0; k < types.Length; k++) total += Frontage(Data.Units[types[k]], rows);
            float gapBetween = 0f;
            for (int k = 0; k < types.Length; k++) gapBetween = Mathf.Max(gapBetween, Data.Units[types[k]].GapMax);
            total += gapBetween * (types.Length - 1);

            // 조선(heading 0)은 왼쪽이 −x, 일본(heading π)은 왼쪽이 +x. 첫 부대가 각 진영의 왼쪽 끝.
            float side = heading == 0f ? 1f : -1f;
            float cursor = -total * 0.5f;
            for (int k = 0; k < types.Length; k++)
            {
                float w = Frontage(Data.Units[types[k]], rows);
                Sim.AddUnit(types[k], centerX + side * (cursor + w * 0.5f), z, heading);
                cursor += w + gapBetween;
            }
        }

        static float Frontage(UnitType type, int rows)
        {
            int cols = (type.Count + rows - 1) / rows;
            return cols * type.GapBase;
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
