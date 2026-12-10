using JoseonWar.Render;
using JoseonWar.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JoseonWar.Controls
{
    /// <summary>
    /// 부대 선택(엑셀 '명령·조작': 좌클릭 = 부대 선택, 좌클릭 드래그 = 박스 안 부대 선택, 빈 곳 클릭 = 해제, Shift = 추가·제거).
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

        bool[] selected;
        bool pressing;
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

            if (mouse.leftButton.wasPressedThisFrame)
            {
                pressing = true;
                pressScreen = currentScreen;
            }
            if (!pressing) return;

            BoxActive = (currentScreen - pressScreen).sqrMagnitude >= boxMinPixels * boxMinPixels;

            if (mouse.leftButton.wasReleasedThisFrame)
            {
                pressing = false;
                Keyboard kb = Keyboard.current;
                bool shift = kb != null && kb.shiftKey.isPressed;
                if (BoxActive) SelectInBox(shift);
                else SelectAtPoint(shift);
                BoxActive = false;
            }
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

        int PickUnit(Vector2 screen)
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
