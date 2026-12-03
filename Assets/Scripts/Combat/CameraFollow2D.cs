using System;
using UnityEngine;

namespace BerserkIdle.Combat
{
    /// <summary>
    /// Frames the side-view battle above the portrait upgrade panel, with room ahead of the hero.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        private static CameraFollow2D _instance;
        public static CameraFollow2D Instance => _instance;

        [Header("Target & Offset")]
        [SerializeField] private Transform _target;
        [SerializeField] private Vector3 _offset = new Vector3(0f, -BattleLane.CameraSize * 0.12f, -10f);
        [SerializeField] private float _smoothSpeed = 6.0f;
        [SerializeField, Min(1f)] private float _orthographicSize = BattleLane.CameraSize;

        private Camera _camera;

        [Header("Limits")]
        [SerializeField] private bool _clampX = false;
        [SerializeField] private float _minX = -10f;
        [SerializeField] private float _maxX = 10f;

        private CameraShake _shake;

        public Transform Target
        {
            get => _target;
            set => _target = value;
        }

        public Vector3 Offset
        {
            get => _offset;
            set => _offset = value;
        }

        private void Awake()
        {
            if (_instance == null) _instance = this;
            else if (_instance != this) Destroy(this);

            _camera = GetComponent<Camera>();
            ConfigureSideView();
            ApplyFraming();
            if (Application.isPlaying && FindObjectOfType<SideScrollBattlefield>() == null)
            {
                var world = new GameObject("SideScroll Battlefield");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(world, gameObject.scene);
                world.AddComponent<SideScrollBattlefield>();
            }
            _shake = GetComponent<CameraShake>();
            if (_target == null)
            {
                var hero = FindObjectOfType<HeroController>();
                if (hero != null) _target = hero.transform;
            }
        }

        private void Start()
        {
            ApplyFraming();
            if (_target == null)
            {
                var hero = FindObjectOfType<HeroController>();
                if (hero != null) _target = hero.transform;
            }

            if (_target != null)
            {
                SnapToTarget();
            }
        }

        private void LateUpdate()
        {
            ApplyFraming();
            if (_target == null)
            {
                var hero = FindObjectOfType<HeroController>();
                if (hero != null) _target = hero.transform;
                if (_target == null) return;
            }

            Vector3 targetPos = GetFollowPosition();

            if (_clampX)
            {
                targetPos.x = Mathf.Clamp(targetPos.x, _minX, _maxX);
            }

            // Smooth follow
            Vector3 smoothedPos = Vector3.Lerp(transform.position, targetPos, _smoothSpeed * Time.deltaTime);
            smoothedPos.y = targetPos.y;

            // Add shake offset if active
            if (_shake != null && _shake.IsShaking)
            {
                smoothedPos += _shake.CurrentShakeOffset;
            }

            transform.position = smoothedPos;
        }

        private void ApplyFraming()
        {
            if (_camera != null && _camera.orthographic)
                _camera.orthographicSize = Mathf.Max(1f, _orthographicSize);
        }

        public void ConfigureSideView()
        {
            _orthographicSize = BattleLane.CameraSize;
            _offset = new Vector3(0f, -BattleLane.CameraSize * 0.12f, -10f);
            var camera = GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = _orthographicSize;
            camera.backgroundColor = new Color(0.67f, 0.84f, 0.84f);
        }

        public void SnapToTarget()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            if (_target != null) transform.position = GetFollowPosition();
        }

        private Vector3 GetFollowPosition()
        {
            float ahead = _camera.orthographicSize * _camera.aspect * 0.42f;
            return new Vector3(_target.position.x + ahead, BattleLane.GroundY + _offset.y, -10f);
        }
    }
}
