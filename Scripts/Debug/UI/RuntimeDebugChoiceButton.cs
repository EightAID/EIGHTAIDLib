#if UNITY_EDITOR || EIGHTAID_TEST_BUILD
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class RuntimeDebugChoiceButton : Button
{
    public PointerEventData PointerClick { get; private set; }

    public override void OnPointerClick(PointerEventData eventData)
    {
        PointerClick = eventData;
        try
        {
            base.OnPointerClick(eventData);
        }
        finally
        {
            PointerClick = null;
        }
    }
}
#endif
