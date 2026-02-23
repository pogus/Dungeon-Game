using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class ButtonHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Color glowColor = new Color(1f, 1f, 0f, 1f);
    [SerializeField] private float glowWidth = 5f;
    
    private Outline outline;
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
        
        outline = gameObject.GetComponent<Outline>();
        if (outline == null)
        {
            outline = gameObject.AddComponent<Outline>();
        }
        
        outline.effectColor = glowColor;
        outline.effectDistance = new Vector2(glowWidth, glowWidth);
        outline.enabled = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Debug.Log($"POINTER ENTERED: {gameObject.name}");
        if (button.interactable)
        {
            outline.enabled = true;
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Debug.Log($"POINTER EXITED: {gameObject.name}");
        outline.enabled = false;
    }
}
