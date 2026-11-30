using UnityEngine;

namespace BlindSpot.World
{
    /// <summary>Simple desktop look-around camera for inspecting the town from the clock tower nest before XR is merged.</summary>
    public class NestLookCamera : MonoBehaviour
    {
        [SerializeField] private float lookSpeed = 90f;
        [SerializeField] private float minPitch = -60f;
        [SerializeField] private float maxPitch = 45f;

        private float yaw;
        private float pitch = -10f;

        private void Start()
        {
            Vector3 euler = transform.eulerAngles;
            yaw = euler.y;
            pitch = euler.x > 180f ? euler.x - 360f : euler.x;
        }

        private void Update()
        {
            float yawDelta = 0f;
            float pitchDelta = 0f;

            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) yawDelta -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) yawDelta += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) pitchDelta -= 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) pitchDelta += 1f;

            if (Input.GetMouseButton(1))
            {
                yawDelta += Input.GetAxis("Mouse X") * 3f;
                pitchDelta -= Input.GetAxis("Mouse Y") * 3f;
            }

            yaw += yawDelta * lookSpeed * Time.deltaTime;
            pitch = Mathf.Clamp(pitch + pitchDelta * lookSpeed * Time.deltaTime, minPitch, maxPitch);

            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
