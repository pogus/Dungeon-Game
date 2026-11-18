using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace PurrLobby
{
    public class ViewManager : MonoBehaviour
    {
        [SerializeField] private List<View> allViews = new();
        [SerializeField] private View defaultView;
        [SerializeField] private Texture2D transitionStone;

        private void Start()
        {
            foreach (var view in allViews)
            {
                HideViewInternal(view);
            }
            ShowViewInternal(defaultView);
        }

        public void ShowView<T>(bool hideOthers = true) where T : View
        {
            foreach (var view in allViews)
            {
                if (!view)
                    continue;
                if (view.GetType() == typeof(T))
                {
                    ShowViewInternal(view);
                }
                else
                {
                    if(hideOthers)
                        HideViewInternal(view);
                }
            }
        }

        internal bool TryPlayGameTransition(string scene)
        {
            return transitionStone != null && TempleLoadingCurtain.LoadGame(transitionStone, scene);
        }

        public void HideView<T>() where T : View
        {
            foreach (var view in allViews)
            {
                if(view.GetType() == typeof(T))
                    HideViewInternal(view);
            }
        }

        private void ShowViewInternal(View view)
        {
            bool entering = !view.canvasGroup.interactable;
            view.canvasGroup.alpha = 1;
            view.canvasGroup.interactable = true;
            view.canvasGroup.blocksRaycasts = true;
            if (entering) view.PlayEntrance();
            view.OnShow();
            view.OnViewShow?.Invoke();
        }

        private void HideViewInternal(View view)
        {
            if(!view)
                return;

            view.ResetEntrance();
            if (view.canvasGroup)
            {
                view.canvasGroup.alpha = 0;
                view.canvasGroup.interactable = false;
                view.canvasGroup.blocksRaycasts = false;
            }
            
            view.OnHide();
            view.OnViewHide?.Invoke();
        }

        #region Events

        public void OnRoomJoined()
        {
            ShowView<LobbyView>();
        }   
        
        public void OnRoomLeft()
        {
            ShowView<MainMenuView>();
        }

        public void OnBrowseClicked()
        {
            ShowView<BrowseView>();
        }
        
        public void OnRoomCreateClicked()
        {
            ShowView<CreatingRoomView>(false);
        }
        
        public void OnJoiningRoom()
        {
            ShowView<LoadingRoomView>(false);
        }

        public void OnLeaveBrowseClicked()
        {
            ShowView<MainMenuView>();
        }

        #endregion
    }
    
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class View : MonoBehaviour
    {
        [SerializeField] private RectTransform entranceHeading;
        [SerializeField] private bool animateButtonHover;
        private CanvasGroup _canvasGroup;
        private CanvasGroup headingGroup;
        private Vector2 headingPosition;
        private Coroutine entrance;
        public CanvasGroup canvasGroup => _canvasGroup;

        public UnityEvent OnViewShow = new();
        public UnityEvent OnViewHide = new();

        protected virtual void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            if (animateButtonHover) MenuButtonHover.AttachToButtons(this);
            if (entranceHeading == null) return;
            headingPosition = entranceHeading.anchoredPosition;
            if (!entranceHeading.TryGetComponent(out headingGroup))
                headingGroup = entranceHeading.gameObject.AddComponent<CanvasGroup>();
        }

        internal void PlayEntrance()
        {
            if (headingGroup == null) return;
            ResetEntrance();
            entrance = StartCoroutine(AnimateHeading());
        }

        internal void ResetEntrance()
        {
            if (headingGroup == null) return;
            if (entrance != null) StopCoroutine(entrance);
            entrance = null;
            entranceHeading.anchoredPosition = headingPosition;
            headingGroup.alpha = 1f;
        }

        private IEnumerator AnimateHeading()
        {
            const float duration = 0.19f;
            float start = Time.unscaledTime;
            for (float t = 0f; t < 1f; t = (Time.unscaledTime - start) / duration)
            {
                float eased = 1f - (1f - t) * (1f - t);
                entranceHeading.anchoredPosition = headingPosition + Vector2.down * (9f * (1f - eased));
                headingGroup.alpha = Mathf.Lerp(0.58f, 1f, eased);
                yield return null;
            }
            entranceHeading.anchoredPosition = headingPosition;
            headingGroup.alpha = 1f;
            entrance = null;
        }

        public virtual void OnShow() {}
        public virtual void OnHide() {}
    }
}
