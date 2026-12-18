using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FourDie.Multiplayer
{
    /// <summary>Busca suelo libre y alcanzable desde el spawn, sin atravesar paredes ni triggers.</summary>
    public static class CoopSpawnPlacement
    {
        public const float Radius = 0.45f;
        public const float Height = 2f;
        private const float Spacing = 1.25f;
        private const float FootClearance = 0.08f;
        private const int SearchRadius = 8;

        public static bool TryFind(Scene scene, Vector3 origin, Quaternion rotation, int count, out Pose[] poses)
        {
            var result = new List<Pose>();
            var visited = new HashSet<Vector2Int>();
            var queue = new Queue<(Vector2Int cell, Vector3 feet)>();
            Physics.SyncTransforms(); // El avatar individual acaba de desactivarse.
            poses = new Pose[0];
            if (count < 1 || count > CoopLobbyState.MaxPlayers || !TryGround(scene, origin, origin.y, out var seed)) return false;
            // Mantener los candidatos dentro del área delimitada por las paredes del escenario.
            Bounds bounds = default;
            bool bounded = false;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var wall in root.GetComponentsInChildren<Collider>())
            {
                if (!wall.enabled || wall.gameObject.tag != "CristalPeligro") continue;
                if (!bounded) { bounds = wall.bounds; bounded = true; }
                else bounds.Encapsulate(wall.bounds);
            }
            if (!bounded || !Inside(bounds, seed)) return false;
            queue.Enqueue((Vector2Int.zero, seed));
            visited.Add(Vector2Int.zero);
            var steps = new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            while (queue.Count > 0 && result.Count < count)
            {
                var node = queue.Dequeue();
                bool separated = true;
                foreach (var placed in result)
                    if (Vector3.Distance(placed.position, node.feet) < Radius * 2f + 0.2f) separated = false;
                if (separated) result.Add(new Pose(node.feet, rotation));
                foreach (var step in steps)
                {
                    var cell = node.cell + step;
                    if (Mathf.Abs(cell.x) > SearchRadius || Mathf.Abs(cell.y) > SearchRadius || visited.Contains(cell)) continue;
                    var probe = origin + rotation * new Vector3(cell.x * Spacing, 0f, cell.y * Spacing);
                    if (!Inside(bounds, probe) || !TryGround(scene, probe, origin.y, out var feet)
                        || Mathf.Abs(feet.y - node.feet.y) > 0.15f) continue;
                    if (ClearSegment(node.feet, feet)) { visited.Add(cell); queue.Enqueue((cell, feet)); }
                }
            }
            poses = result.ToArray();
            return poses.Length == count;
        }

        private static bool Inside(Bounds bounds, Vector3 p) => p.x >= bounds.min.x + Radius
            && p.x <= bounds.max.x - Radius && p.z >= bounds.min.z + Radius && p.z <= bounds.max.z - Radius;

        public static bool IsClear(Vector3 feet)
        {
            foreach (var collider in Physics.OverlapCapsule(feet + Vector3.up * Radius,
                feet + Vector3.up * (Height - Radius), Radius, ~0, QueryTriggerInteraction.Collide))
                if (collider.GetComponentInParent<CoopLevelAvatar>() == null) return false;
            return true;
        }

        public static bool IsSupported(Scene scene, Vector3 feet)
        {
            // Comprobar también los bordes del apoyo; el rayo central solo no detecta un borde de suelo.
            var offsets = new[] { Vector3.zero, Vector3.right * Radius, Vector3.left * Radius,
                Vector3.forward * Radius, Vector3.back * Radius };
            foreach (var offset in offsets)
            {
                RaycastHit? nearest = null;
                foreach (var hit in Physics.RaycastAll(feet + offset + Vector3.up * 0.15f, Vector3.down,
                    0.35f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.GetComponentInParent<CoopLevelAvatar>() == null
                        && (!nearest.HasValue || hit.distance < nearest.Value.distance)) nearest = hit;
                if (!nearest.HasValue) return false;
                var ground = nearest.Value;
                if (ground.collider.gameObject.scene != scene || ground.normal.y < 0.98f
                    || Mathf.Abs(ground.point.y - (feet.y - FootClearance)) > 0.05f
                    || ground.collider.GetComponentInParent<PlataformaMovil>() != null) return false;
            }
            return true;
        }

        private static bool TryGround(Scene scene, Vector3 probe, float referenceY, out Vector3 feet)
        {
            feet = default;
            var hits = Physics.RaycastAll(new Vector3(probe.x, referenceY + 3f, probe.z), Vector3.down,
                4f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (hit.collider.gameObject.scene != scene || hit.normal.y < 0.98f
                    || Mathf.Abs(hit.point.y - referenceY) > 0.6f
                    || hit.collider.GetComponentInParent<PlataformaMovil>() != null
                    || hit.collider.GetComponentInParent<CharacterController>() != null) continue;
                // Evitar apoyar los pies sobre el techo de una pared o elemento de cristal.
                if (hit.collider.gameObject.tag == "CristalPeligro") continue;
                var position = hit.point + Vector3.up * FootClearance;
                if (!IsClear(position) || !IsSupported(scene, position)) continue;
                feet = position;
                return true;
            }
            return false;
        }

        private static bool ClearSegment(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            return !Physics.CapsuleCast(from + Vector3.up * Radius, from + Vector3.up * (Height - Radius),
                Radius, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Collide);
        }
    }
}
