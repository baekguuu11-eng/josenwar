using UnityEngine;

namespace JoseonWar.Controls
{
    /// <summary>
    /// 마우스 지점 계산(Physics 레이캐스트 미사용).
    /// - 바닥: 카메라 광선과 y=0 평면의 교점.
    /// - 병사 큐브: 광선과 회전된 상자의 교차(슬랩 방식).
    /// </summary>
    public static class PickMath
    {
        public static bool TryGround(Camera cam, Vector2 screen, out float x, out float z)
        {
            Ray ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            x = z = 0f;
            if (ray.direction.y > -0.0001f) return false;   // 하늘을 가리킴
            float t = -ray.origin.y / ray.direction.y;
            x = ray.origin.x + ray.direction.x * t;
            z = ray.origin.z + ray.direction.z * t;
            return true;
        }

        /// <summary>
        /// 광선이 병사 상자(바닥 중심 (px, pz), 방향 heading, 가로 width·높이 height·두께 depth)에 맞으면 거리 t를 돌려준다.
        /// </summary>
        public static bool RayHitsBox(Ray ray, float px, float pz, float heading, float width, float height, float depth, out float t)
        {
            float sin = Mathf.Sin(heading), cos = Mathf.Cos(heading);

            // 월드 → 상자 로컬(상자 중심 원점, 정면 +z)
            float ox = ray.origin.x - px, oy = ray.origin.y - height * 0.5f, oz = ray.origin.z - pz;
            float dx = ray.direction.x, dy = ray.direction.y, dz = ray.direction.z;
            float lox = cos * ox - sin * oz, loz = sin * ox + cos * oz;
            float ldx = cos * dx - sin * dz, ldz = sin * dx + cos * dz;

            float tMin = 0f, tMax = float.MaxValue;
            t = 0f;
            if (!Slab(lox, ldx, width * 0.5f, ref tMin, ref tMax)) return false;
            if (!Slab(oy, dy, height * 0.5f, ref tMin, ref tMax)) return false;
            if (!Slab(loz, ldz, depth * 0.5f, ref tMin, ref tMax)) return false;
            t = tMin;
            return true;
        }

        static bool Slab(float origin, float dir, float half, ref float tMin, ref float tMax)
        {
            if (dir > -1e-6f && dir < 1e-6f) return origin >= -half && origin <= half;
            float t1 = (-half - origin) / dir;
            float t2 = (half - origin) / dir;
            if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
            if (t1 > tMin) tMin = t1;
            if (t2 < tMax) tMax = t2;
            return tMin <= tMax;
        }
    }
}
