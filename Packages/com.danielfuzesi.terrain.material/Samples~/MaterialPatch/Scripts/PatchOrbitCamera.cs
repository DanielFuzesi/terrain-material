namespace DanielFuzesi.Terrain.Material.Samples
{
    using UnityEngine;

    /// <summary>
    /// Circles the camera slowly around the patch: yaw and pitch in degrees around the target, distance in metres.
    /// The scene sets them from the patch size: a three-quarter view that turns once every two minutes.
    /// </summary>
    public sealed class PatchOrbitCamera : MonoBehaviour
    {
        [SerializeField] private Vector3 target = new Vector3(0f, 25.6f, 0f);
        [SerializeField, Min(1f)] private float distance = 1280f;
        [SerializeField, Range(-89f, 89f)] private float pitchDegrees = 28f;
        [SerializeField] private float startYawDegrees = 225f;
        [SerializeField] private float degreesPerSecond = 3f;

        private float elapsed;

        private void OnEnable()
        {
            elapsed = 0f;
            Place();
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            Place();
        }

        private void Place()
        {
            // Turning the camera one way looks like the patch turning the other way.
            float yaw = (startYawDegrees - degreesPerSecond * elapsed) * Mathf.Deg2Rad;
            float pitch = pitchDegrees * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
            Vector3 position = target + direction * distance;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, Vector3.up));
        }
    }
}
