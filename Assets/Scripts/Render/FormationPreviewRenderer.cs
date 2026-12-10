using JoseonWar.Controls;
using JoseonWar.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace JoseonWar.Render
{
    /// <summary>
    /// 우클릭 드래그 중 대형 미리보기 점을 바닥에 그린다(확정 규칙 '미리보기': 초록 정상 / 노랑 보정 / 빨강 불가). 선택 부대마다 따로 그린다.
    /// 반투명 대신 납작한 판으로 그린다(임시).
    /// </summary>
    public class FormationPreviewRenderer : MonoBehaviour
    {
        const int MaxPerCall = 1023;

        [Header("임시 모양")]
        public float markerSize = 0.35f;
        public float markerHeight = 0.04f;

        public Color okColor = new Color(0.2f, 0.9f, 0.3f);
        public Color adjustedColor = new Color(1f, 0.85f, 0.1f);
        public Color invalidColor = new Color(0.95f, 0.15f, 0.15f);

        BattleSim sim;
        FormationInput input;
        Material material;
        Mesh mesh;
        Matrix4x4[] matrices;
        Bounds worldBounds;
        MaterialPropertyBlock[] statusProps;

        public void Init(BattleSim sim, FormationInput input, Material material, Bounds worldBounds)
        {
            this.sim = sim;
            this.input = input;
            this.material = material;
            this.worldBounds = worldBounds;
            mesh = CubeMeshFactory.Create();
            matrices = new Matrix4x4[sim.Soldiers.Capacity];

            int baseColor = Shader.PropertyToID("_BaseColor");
            statusProps = new MaterialPropertyBlock[3];
            Color[] colors = { okColor, adjustedColor, invalidColor };
            for (int k = 0; k < 3; k++)
            {
                statusProps[k] = new MaterialPropertyBlock();
                statusProps[k].SetColor(baseColor, colors[k]);
            }
        }

        void LateUpdate()
        {
            if (sim == null || input == null || material == null) return;

            // 선택 부대마다 자기 대형의 점을 그린다(여러 부대면 나란히, v5.7). 행렬 배열은 부대별로 이어서 채운다.
            int offset = 0;
            var scale = new Vector3(markerSize, markerHeight, markerSize);
            for (int p = 0; p < input.PreviewCount; p++)
            {
                FormationPlan plan = input.PreviewPlanAt(p);
                int count = sim.Units.AliveCount[input.PreviewUnitAt(p)];
                if (count == 0 || offset + count > matrices.Length) continue;
                float fwdX = Mathf.Sin(plan.Heading), fwdZ = Mathf.Cos(plan.Heading);
                Quaternion rot = Quaternion.Euler(0f, plan.Heading * Mathf.Rad2Deg, 0f);
                for (int k = 0; k < count; k++)
                {
                    FormationMath.SlotWorld(k, count, plan.Columns, plan.Gap, plan.CenterX, plan.CenterZ, fwdX, fwdZ, out float x, out float z);
                    matrices[offset + k] = Matrix4x4.TRS(new Vector3(x, markerHeight * 0.5f, z), rot, scale);
                }

                var rp = new RenderParams(material)
                {
                    worldBounds = worldBounds,
                    matProps = statusProps[plan.Status],
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                };
                for (int start = 0; start < count; start += MaxPerCall)
                {
                    int c = count - start < MaxPerCall ? count - start : MaxPerCall;
                    Graphics.RenderMeshInstanced(rp, mesh, 0, matrices, c, offset + start);
                }
                offset += count;
            }
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
