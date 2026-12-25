using GorillaExtensions;
using MonoSandbox.Behaviours.Managers;
using UnityEngine;

namespace MonoSandbox.Behaviours.UI
{
    public abstract class MenuButton : MonoBehaviour
    {
        public SandboxMenu _list;
        public GameObject _text;

        private Vector3 _btnScale, _txtScale;
        private Color _shown;
        private bool _flipping, _active;
        private float _scale = 1f, _time;

        private float _lastTime;

        protected abstract bool IsActive { get; }
        protected abstract float Cooldown { get; }
        protected abstract void Press();

        public void Start()
        {
            _active = IsActive;
            _btnScale = transform.localScale;
            _txtScale = _text.transform.localScale;
            Show(TargetColor);
        }

        private Color TargetColor => _active ? ThemeManager.Accent(_list.Theme) : ThemeManager.ButtonOff;

        private void Show(Color color)
        {
            _shown = color;
            gameObject.GetComponent<Renderer>().material.color = color;
        }

        public void Update()
        {
            if (_active != IsActive)
            {
                _active = !_active;
                _flipping = true;
                _time = Mathf.PI * -0.5f;
            }

            if (_flipping)
            {
                _time += Time.deltaTime * 18f;
                _scale = Mathf.Abs(Mathf.Sin(_time));

                if (_time >= Mathf.PI * 0.5f)
                {
                    _scale = 1f;
                    _flipping = false;
                }
            }

            if ((!_flipping || _time > 0) && _shown != TargetColor) Show(TargetColor);

            transform.localScale = _btnScale.WithY(_btnScale.y * _scale);
            _text.transform.localScale = _txtScale.WithY(_txtScale.y * _scale);
        }

        public void OnTriggerEnter(Collider other)
        {
            if (_list.IsRemote) return;
            if (other.TryGetComponent(out GorillaTriggerColliderHandIndicator component) && !component.isLeftHand && Time.time > (_lastTime + Cooldown))
            {
                _lastTime = Time.time;
                GorillaTagger.Instance.StartVibration(component.isLeftHand, GorillaTagger.Instance.tapHapticStrength / 2f, GorillaTagger.Instance.tapHapticDuration);
                Press();
            }
        }
    }
}
