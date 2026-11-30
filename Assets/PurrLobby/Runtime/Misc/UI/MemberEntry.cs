using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PurrLobby
{
    public class MemberEntry : MonoBehaviour
    {
        [SerializeField] private TMP_Text userName;
        [SerializeField] private RawImage avatar;
        [SerializeField] private Color readyColor;
        [Tooltip("Icon of the character this member has picked; updates live as they change it.")]
        [SerializeField] private Image characterIcon;

        /// <summary>
        /// Character id -> icon. Set by the game (this assembly can't see its character roster);
        /// an empty or unknown id should resolve to the default character.
        /// </summary>
        public static System.Func<string, Sprite> ResolveCharacterIcon;

        private Color _defaultColor;
        private string _memberId;
        private string _characterId;
        public string MemberId => _memberId;

        public void Init(LobbyUser user)
        {
            _defaultColor = userName.color;
            _memberId = user.Id;
            avatar.texture = user.Avatar;
            SetStatus(user);
            SetCharacter(user.CharacterId);
        }

        public void SetStatus(LobbyUser user)
        {
            string name = DisplayText.Safe(userName, user.DisplayName);
            userName.text = user.WaitingForPassword ? name + " (waiting for password)" : name;
            SetReady(user.IsReady && !user.WaitingForPassword);
        }

        private void SetReady(bool isReady)
        {
            userName.color = isReady ? readyColor : _defaultColor;
        }

        public void SetAvatar(Texture2D texture)
        {
            if (texture != null && avatar.texture != texture)
                avatar.texture = texture;
        }

        private Button kickButton;
        private System.Action kickAction;

        /// <summary>Host-only cross next to the name. Built on first use so the prefab stays unchanged.</summary>
        public void SetKick(bool show, System.Action onKick, Sprite backing)
        {
            kickAction = onKick;
            if (!show)
            {
                if (kickButton != null) kickButton.gameObject.SetActive(false);
                return;
            }
            if (kickButton == null) BuildKickButton(backing);
            kickButton.gameObject.SetActive(true);
        }

        private void BuildKickButton(Sprite backing)
        {
            var go = new GameObject("Kick", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            // Just left of the character portrait at the row's right edge.
            rect.anchoredPosition = new Vector2(characterIcon != null ? -86f : -18f, 0f);
            rect.sizeDelta = new Vector2(46f, 46f);

            var image = go.GetComponent<Image>();
            image.sprite = backing;
            image.type = backing != null && backing.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = new Color(0.55f, 0.5f, 0.42f, 1f);

            // Two thin bars make the cross, so it never depends on a font glyph.
            var cream = new Color(1f, 0.937f, 0.788f, 1f);
            for (int i = 0; i < 2; i++)
            {
                var bar = new GameObject(i == 0 ? "Bar A" : "Bar B", typeof(RectTransform), typeof(Image));
                var barRect = (RectTransform)bar.transform;
                barRect.SetParent(rect, false);
                barRect.anchorMin = barRect.anchorMax = barRect.pivot = new Vector2(0.5f, 0.5f);
                barRect.sizeDelta = new Vector2(24f, 4f);
                barRect.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 45f : -45f);
                var barImage = bar.GetComponent<Image>();
                barImage.color = cream;
                barImage.raycastTarget = false;
            }

            kickButton = go.GetComponent<Button>();
            kickButton.targetGraphic = image;
            var colors = kickButton.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.55f, 0.45f, 1f);
            colors.pressedColor = new Color(0.8f, 0.35f, 0.3f, 1f);
            colors.fadeDuration = 0.12f;
            kickButton.colors = colors;
            kickButton.navigation = new Navigation { mode = Navigation.Mode.None };
            kickButton.onClick.AddListener(() => kickAction?.Invoke());
        }

        public void SetCharacter(string characterId)
        {
            if (characterIcon == null || (_characterId == characterId && characterIcon.sprite != null)) return;
            _characterId = characterId;

            characterIcon.sprite = ResolveCharacterIcon?.Invoke(characterId);
            // No pick yet (member data empty): show the default dimmed, so the slot reads as "choosing".
            characterIcon.color = string.IsNullOrEmpty(characterId) ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            characterIcon.enabled = characterIcon.sprite != null;
        }
    }
}
