using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PurrLobby
{
    public class CodeButton : MonoBehaviour
    {
        [SerializeField] private TMP_Text codeText;

        private string _roomId;
        private bool roomCodeMode;
        private Action editCode;
        private Button button;
        private string lastCode;
        private bool wasEditable;

        internal void ShowRoomCode(string code, bool canEdit, Action edit)
        {
            if (button == null) button = GetComponent<Button>();
            if (roomCodeMode && code == lastCode && canEdit == wasEditable) return;
            roomCodeMode = true;
            lastCode = code;
            wasEditable = canEdit;
            editCode = edit;
            button.interactable = canEdit;
            codeText.text = string.IsNullOrEmpty(code) ? string.Empty : "Room Code: " + code + (canEdit ? "  (edit)" : "");
        }
        private Coroutine _clickEffectCoroutine;
        
        public void Init(string roomId)
        {
            _roomId = roomId;
            codeText.text = _roomId;
        }

        public void CopyCode()
        {
            if (roomCodeMode)
            {
                if (button.interactable) editCode?.Invoke();
                return;
            }

            GUIUtility.systemCopyBuffer = _roomId;
            
            if(_clickEffectCoroutine != null)
                StopCoroutine(_clickEffectCoroutine);
            _clickEffectCoroutine = StartCoroutine(ClickEffect());
            
        }

        private WaitForSeconds _wait = new (0.13f);
        private WaitForSeconds _waitToReturn = new (1f);
        private IEnumerator ClickEffect()
        {
            codeText.text = "Copied!"; 

            yield return _waitToReturn;
            
            codeText.text = "";
            for (int i = 0; i < _roomId.Length; i++)
            {
                codeText.text += _roomId[i];
                yield return _wait;
            }
        }
    }
}
