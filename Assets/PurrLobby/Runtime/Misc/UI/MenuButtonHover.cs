using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PurrLobby
{
    public sealed class MenuButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Button button;
        private Quaternion restRotation;
        private Vector3 restScale;
        private bool hovered;
        private float blend;
        private float elapsed;

        internal static void AttachToButtons(Component root)
        {
            foreach (Button target in root.GetComponentsInChildren<Button>(true))
                if (!target.TryGetComponent<MenuButtonHover>(out _))
                    target.gameObject.AddComponent<MenuButtonHover>();
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            restRotation = transform.localRotation;
            restScale = transform.localScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!button.IsInteractable()) return;
            hovered = true;
            elapsed = 0f;
        }

        public void OnPointerExit(PointerEventData eventData) => hovered = false;

        private void Update()
        {
            if (!hovered && blend == 0f) return;
            float step = Time.unscaledDeltaTime;
            elapsed += step;
            blend = Mathf.MoveTowards(blend, hovered && button.IsInteractable() ? 1f : 0f, step * 8f);
            float wobble = Mathf.Sin(elapsed * 21f) * Mathf.Exp(-elapsed * 7f) * 2.7f;
            transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, wobble * blend);
            transform.localScale = restScale * (1f + blend * 0.025f);
            if (blend == 0f) ResetPose();
        }

        public void ResetPose()
        {
            hovered = false;
            blend = 0f;
            transform.localRotation = restRotation;
            transform.localScale = restScale;
        }
    }
}
