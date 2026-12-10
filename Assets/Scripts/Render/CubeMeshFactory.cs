using UnityEngine;

namespace JoseonWar.Render
{
    /// <summary>크기 1의 큐브 메시(중심이 원점)를 코드로 만든다. 기본 도형(CreatePrimitive)은 콜라이더가 붙어서 쓰지 않는다.</summary>
    public static class CubeMeshFactory
    {
        public static Mesh Create()
        {
            var v = new Vector3[24];
            var n = new Vector3[24];
            var t = new int[36];

            // 면: +x, -x, +y, -y, +z, -z. 삼각형 (v0, v1, v2)의 Cross(v1-v0, v2-v0)가 바깥(법선)을 향하게 =
            // 바깥에서 볼 때 시계 방향(Unity 앞면).
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            for (int f = 0; f < 6; f++)
            {
                Vector3 normal = normals[f];
                Vector3 up = f == 2 || f == 3 ? Vector3.forward : Vector3.up;
                Vector3 side = Vector3.Cross(normal, up);
                Vector3 c = normal * 0.5f;
                int b = f * 4;
                v[b + 0] = c + (-side - up) * 0.5f;
                v[b + 1] = c + (-side + up) * 0.5f;
                v[b + 2] = c + (side + up) * 0.5f;
                v[b + 3] = c + (side - up) * 0.5f;
                for (int k = 0; k < 4; k++) n[b + k] = normal;
                int ti = f * 6;
                t[ti + 0] = b + 0; t[ti + 1] = b + 1; t[ti + 2] = b + 2;
                t[ti + 3] = b + 0; t[ti + 4] = b + 2; t[ti + 5] = b + 3;
            }

            var mesh = new Mesh { name = "SoldierCube" };
            mesh.vertices = v;
            mesh.normals = n;
            mesh.triangles = t;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
