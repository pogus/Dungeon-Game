using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIDebugHelper : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Debug.Log("=== MOUSE CLICK DETECTED ===");
            Debug.Log($"Mouse Position: {Input.mousePosition}");
            Debug.Log($"Cursor visible: {Cursor.visible}");
            Debug.Log($"Cursor lockState: {Cursor.lockState}");
            
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                Debug.LogError("NO EVENTSYSTEM FOUND!");
                return;
            }
            
            Debug.Log($"EventSystem: {eventSystem.name}");
            Debug.Log($"EventSystem enabled: {eventSystem.enabled}");
            
            PointerEventData pointerData = new PointerEventData(eventSystem);
            pointerData.position = Input.mousePosition;
            
            var results = new System.Collections.Generic.List<RaycastResult>();
            eventSystem.RaycastAll(pointerData, results);
            
            Debug.Log($"Raycast hits: {results.Count}");
            foreach (var result in results)
            {
                Debug.Log($"  - Hit: {result.gameObject.name} (Layer: {LayerMask.LayerToName(result.gameObject.layer)})");
                
                Button btn = result.gameObject.GetComponent<Button>();
                if (btn != null)
                {
                    Debug.Log($"    Button found! Interactable: {btn.interactable}");
                    Debug.Log($"    OnClick listener count: {btn.onClick.GetPersistentEventCount()}");
                }
            }
            
            GameObject currentSelected = eventSystem.currentSelectedGameObject;
            if (currentSelected != null)
            {
                Debug.Log($"Currently selected: {currentSelected.name}");
            }
            else
            {
                Debug.Log("No GameObject selected");
            }
        }
    }
}
