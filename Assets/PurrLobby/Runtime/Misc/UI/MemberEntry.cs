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
            userName.text = user.DisplayName;
            SetReady(user.IsReady);
            SetCharacter(user.CharacterId);
        }

        public void SetReady(bool isReady)
        {
            userName.color = isReady ? readyColor : _defaultColor;
        }

        public void SetAvatar(Texture2D texture)
        {
            if (texture != null && avatar.texture != texture)
                avatar.texture = texture;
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
