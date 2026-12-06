using Engine;

namespace Game {
    public static class BlockCollision {
        public static float? Raycast(Block block,
            Ray3 ray,
            SubsystemTerrain terrain,
            long value,
            bool useInteractionBoxes,
            out int nearestBoxIndex,
            out BoundingBox nearestBox) {
            BoundingBox[] boxes = useInteractionBoxes
                ? block.GetCustomInteractionBoxes(terrain, value)
                : block.GetCustomCollisionBoxes(terrain, value);
            float? nearestDistance = null;
            nearestBoxIndex = 0;
            for (int i = 0; i < boxes.Length; i++) {
                float? distance = ray.Intersection(boxes[i]);
                if (distance.HasValue && (!nearestDistance.HasValue || distance.Value < nearestDistance.Value)) {
                    nearestBoxIndex = i;
                    nearestDistance = distance;
                }
            }
            nearestBox = boxes.Length > 0 ? boxes[nearestBoxIndex] : default;
            return nearestDistance;
        }
    }
}
