using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Drag across the preview image to spin the character; it keeps turning a little after you let go.</summary>
public class CharacterPreviewDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private CharacterPreviewStage stage;
    [SerializeField] private float degreesPerPixel = 0.4f;

    public void OnBeginDrag(PointerEventData eventData) => stage.SetDragging(true);

    public void OnDrag(PointerEventData eventData) => stage.Spin(eventData.delta.x, degreesPerPixel);

    public void OnEndDrag(PointerEventData eventData) => stage.SetDragging(false);
}
