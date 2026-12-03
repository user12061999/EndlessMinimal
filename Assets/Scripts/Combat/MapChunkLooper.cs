using UnityEngine;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Repositions background map chunks seamlessly as the camera follows the hero.
    /// Provides infinite horizontal terrain without performance overhead.
    /// </summary>
    public class MapChunkLooper : MonoBehaviour
    {
        [SerializeField] private Transform[] _chunks;
        [SerializeField] private float _chunkWidth = 19.2f;
        [SerializeField] private Transform _cameraTransform;

        private void Awake()
        {
            if (_cameraTransform == null && Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            if (_chunks == null || _chunks.Length == 0)
            {
                int count = transform.childCount;
                _chunks = new Transform[count];
                for (int i = 0; i < count; i++)
                {
                    _chunks[i] = transform.GetChild(i);
                }
            }
        }

        private void LateUpdate()
        {
            if (_cameraTransform == null)
            {
                if (Camera.main != null) _cameraTransform = Camera.main.transform;
                if (_cameraTransform == null) return;
            }

            float camX = _cameraTransform.position.x;
            float totalWidth = _chunkWidth * _chunks.Length;
            float halfSpan = totalWidth * 0.5f;

            for (int i = 0; i < _chunks.Length; i++)
            {
                var chunk = _chunks[i];
                if (chunk == null) continue;

                float diff = camX - chunk.position.x;
                if (diff > halfSpan)
                {
                    chunk.position += new Vector3(totalWidth, 0f, 0f);
                }
                else if (diff < -halfSpan)
                {
                    chunk.position -= new Vector3(totalWidth, 0f, 0f);
                }
            }
        }
    }
}
