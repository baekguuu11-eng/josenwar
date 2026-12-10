using JoseonWar.Render;
using JoseonWar.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JoseonWar.Controls
{
    /// <summary>
    /// 부대 선택(엑셀 '명령·조작'): 좌클릭 = 부대 선택, 좌클릭 드래그 = 박스 안 부대 선택, 빈 곳 클릭 = 해제, Shift = 추가·제거.
    /// 선택된 부대가 없을 때는 우클릭 드래그도 박스 선택이다(v5.3 사용자 결정). 부대가 선택되면 우클릭은 FormationInput의 이동·대형 명령이 된다.
    /// - 좌클릭: 광선이 맞은 가장 가까운 병사 큐브의 부대. 큐브 사이 틈을 눌러도 되도록, 바닥 지점이 병사에서
    ///   간격의 절반 안이면 그 부대로 본다.
    /// - 좌클릭 드래그(box_select_min_px 이상): 화면 사각형 안에 병사가 한 명이라도 있는 부대.
    /// 선택은 화면 쪽 상태다(시뮬레이션 결과에 영향 없음).
    /// </summary>
    public class UnitSelection : MonoBehaviour
    {
        BattleSim sim;
        SoldierRenderer soldierRenderer;
        float boxMinPixels;
        Camera cam;

        const int ButtonNone = 0;
        const int ButtonLeft = 1;
        const int ButtonRight = 2;

        bool[] selected;
        int activeButton;
        Vector2 pressScreen;
        Vector2 currentScreen;
        GUIStyle boxStyle;

        public int SelectedCount { get; private set; }

        /// <summary>박스 선택 사각형을 그리는 중인지.</summary>
        public bool BoxActive { get; private set; }

        public void Init(BattleSim sim, SoldierRenderer soldierRenderer, float boxMinPixels)
        {
            this.sim = sim;
            this.soldierRenderer = soldierRenderer;
            this.boxMinPixels = boxMinPixels;
            selected = new bool[sim.Units.Count];
        }

        public bool IsSelected(int unit) => selected != null && selected[unit];

        /// <summary>선택된 첫 부대(없으면 -1).</summary>
        public int FirstSelected()
        {
            if (selected == null) return -1;
            for (int u = 0; u < selected.Length; u++) if (selected[u]) return u;
            return -1;
        }

        void Update()
        {
            Mouse mouse = Mouse.current;
            if (sim == null || mouse == null) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            currentScreen = mouse.position.ReadValue();
            DropGoneUnits();

            if (activeButton == ButtonNone)
            {
                if (mouse.leftButton.wasPressedThisFrame) Begin(ButtonLeft);
                // 우클릭은 선택된 부대가 없을 때만 박스 선택으로 쓴다(누르는 순간 기준)
                else if (mouse.rightButton.wasPressedThisFrame && SelectedCount == 0) Begin(ButtonRight);
            }
            if (activeButton == ButtonNone) return;

            BoxActive = (currentScreen - pressScreen).sqrMagnitude >= boxMinPixels * boxMinPixels;

            bool released = activeButton == ButtonLeft ? mouse.leftButton.wasReleasedThisFrame : mouse.rightButton.wasReleasedThisFrame;
            if (released)
            {
                Keyboard kb = Keyboard.current;
                bool shift = kb != null && kb.shiftKey.isPressed;
                if (BoxActive) SelectInBox(shift);
                else if (activeButton == ButtonLeft) SelectAtPoint(shift);
                // 우클릭을 끌지 않고 뗀 경우: 선택이 없으므로 아무 일도 하지 않는다
                activeButton = ButtonNone;
                BoxActive = false;
            }
        }

        // 전멸하거나 맵 밖으로 모두 달아난 부대는 선택에서 뺀다
        void DropGoneUnits()
        {
            bool changed = false;
            for (int u = 0; u < selected.Length; u++)
            {
                if (selected[u] && sim.Units.AliveCount[u] == 0)
                {
                    selected[u] = false;
                    changed = true;
                }
            }
            if (changed) Recount();
        }

        void Begin(int button)
        {
            activeButton = button;
            pressScreen = currentScreen;
            BoxActive = false;
        }

        void SelectAtPoint(bool shift)
        {
            int unit = PickUnit(currentScreen);
            if (!shift) Clear();
            if (unit >= 0) selected[unit] = shift ? !selected[unit] : true;
            Recount();
        }

        void SelectInBox(bool shift)
        {
            if (!shift) Clear();
            float xMin = Mathf.Min(pressScreen.x, currentScreen.x), xMax = Mathf.Max(pressScreen.x, currentScreen.x);
            float yMin = Mathf.Min(pressScreen.y, currentScreen.y), yMax = Mathf.Max(pressScreen.y, currentScreen.y);

            SoldierArrays s = sim.Soldiers;
            UnitArrays units = sim.Units;
            for (int u = 0; u < units.Count; u++)
            {
                int first = units.FirstSoldier[u];
                int end = first + units.SoldierCount[u];
                for (int i = first; i < end; i++)
                {
                    if (!s.Alive[i]) continue;
                    Vector3 p = cam.WorldToScreenPoint(new Vector3(s.PosX[i], soldierRenderer.soldierHeight * 0.5f, s.PosZ[i]));
                    if (p.z <= 0f) continue;   // 카메라 뒤
                    if (p.x >= xMin && p.x <= xMax && p.y >= yMin && p.y <= yMax)
                    {
                        selected[u] = true;
                        break;
                    }
                }
            }
            Recount();
        }

        /// <summary>화면 지점 아래의 부대(큐브에 직접 맞거나 큐브 사이 틈). 없으면 -1. 공격 명령(적 부대 우클릭)에도 쓴다.</summary>
        public int PickUnit(Vector2 screen)
        {
            Ray ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            SoldierArrays s = sim.Soldiers;
            UnitArrays units = sim.Units;

            // 1) 큐브에 직접 맞은 가장 가까운 병사
            int best = -1;
            float bestT = float.MaxValue;
            for (int u = 0; u < units.Count; u++)
            {
                float w = sim.TypeOf(u).CubeWidth;
                float h = soldierRenderer.soldierHeight;
                float d = w * soldierRenderer.depthRatio;
                int first = units.FirstSoldier[u];
                int end = first + units.SoldierCount[u];
                for (int i = first; i < end; i++)
                {
                    if (!s.Alive[i]) continue;
                    if (PickMath.RayHitsBox(ray, s.PosX[i], s.PosZ[i], s.Heading[i], w, h, d, out float t) && t < bestT)
                    {
                        bestT = t;
                        best = u;
                    }
                }
            }
            if (best >= 0) return best;

            // 2) 큐브 사이 틈: 바닥 지점에서 간격의 절반 안에 병사가 있는 부대
            if (!PickMath.TryGround(cam, screen, out float gx, out float gz)) return -1;
            float bestD2 = float.MaxValue;
            for (int u = 0; u < units.Count; u++)
            {
                float reach = units.Gap[u] * 0.5f;
                float reach2 = reach * reach;
                int first = units.FirstSoldier[u];
                int end = first + units.SoldierCount[u];
                for (int i = first; i < end; i++)
                {
                    if (!s.Alive[i]) continue;
                    float dx = s.PosX[i] - gx, dz = s.PosZ[i] - gz;
                    float d2 = dx * dx + dz * dz;
                    if (d2 <= reach2 && d2 < bestD2)
                    {
                        bestD2 = d2;
                        best = u;
                    }
                }
            }
            return best;
        }

        void Clear()
        {
            for (int u = 0; u < selected.Length; u++) selected[u] = false;
        }

        void Recount()
        {
            int n = 0;
            for (int u = 0; u < selected.Length; u++) if (selected[u]) n++;
            SelectedCount = n;
        }

        void OnGUI()
        {
            if (!BoxActive) return;
            if (boxStyle == null)
            {
                boxStyle = new GUIStyle(GUI.skin.box);
            }
            // GUI 좌표는 위가 0
            float xMin = Mathf.Min(pressScreen.x, currentScreen.x), xMax = Mathf.Max(pressScreen.x, currentScreen.x);
            float yMin = Mathf.Min(pressScreen.y, currentScreen.y), yMax = Mathf.Max(pressScreen.y, currentScreen.y);
            GUI.Box(new Rect(xMin, Screen.height - yMax, xMax - xMin, yMax - yMin), GUIContent.none, boxStyle);
        }
    }
}
