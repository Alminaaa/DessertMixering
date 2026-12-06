using System;
using UnityEngine;

/// <summary>
/// A purely visual item that flies in an arc from one point to a target, then disappears.
/// Used when items move between the player and stands. The real inventory change
/// happens immediately in code, so nothing is lost if the game closes mid-flight.
///
/// Not added by hand: created with ItemFlyer.Spawn(...).
/// </summary>
public class ItemFlyer : MonoBehaviour
{
    private Transform target;
    private Vector3 targetOffset;
    private Vector3 startPosition;
    private Vector3 lastTargetPosition;
    private Vector3 startScale;
    private float duration;
    private float arcHeight;
    private float shrinkTo;
    private float elapsed;
    private Action onArrive;

    /// <summary>
    /// Creates a flying copy of visualPrefab that looks like the item.
    /// The target can move (e.g. the player): the item follows it.
    /// Without a target (null), targetOffset is used as a fixed world position.
    /// </summary>
    public static ItemFlyer Spawn(SpriteRenderer visualPrefab, ItemData item, Vector3 from,
        Transform target, Vector3 targetOffset, float duration, float arcHeight,
        int sortingOrder, float shrinkTo = 1f, Action onArrive = null)
    {
        if (visualPrefab == null)
        {
            onArrive?.Invoke();
            return null;
        }

        SpriteRenderer visual = Instantiate(visualPrefab, from, Quaternion.identity);
        ApplyItemLook(visual, item);
        visual.sortingOrder = sortingOrder;

        ItemFlyer flyer = visual.gameObject.AddComponent<ItemFlyer>();
        flyer.target = target;
        flyer.targetOffset = targetOffset;
        flyer.startPosition = from;
        flyer.lastTargetPosition = target != null ? target.position + targetOffset : targetOffset;
        flyer.startScale = visual.transform.localScale;
        flyer.duration = Mathf.Max(0.01f, duration);
        flyer.arcHeight = arcHeight;
        flyer.shrinkTo = shrinkTo;
        flyer.onArrive = onArrive;
        return flyer;
    }

    /// <summary>Shows the item's icon, or the placeholder color when it has no icon yet.</summary>
    public static void ApplyItemLook(SpriteRenderer spriteRenderer, ItemData item)
    {
        if (spriteRenderer == null || item == null)
            return;

        if (item.icon != null)
        {
            spriteRenderer.sprite = item.icon;
            spriteRenderer.color = Color.white;
        }
        else
        {
            spriteRenderer.color = item.placeholderColor;
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);

        // Keep following a moving target; if it disappears, fly to its last position.
        if (target != null)
            lastTargetPosition = target.position + targetOffset;

        Vector3 end = lastTargetPosition;
        end.z = startPosition.z;

        Vector3 position = Vector3.Lerp(startPosition, end, t * t * (3f - 2f * t));
        position.y += Mathf.Sin(t * Mathf.PI) * arcHeight;

        transform.position = position;
        transform.localScale = startScale * Mathf.Lerp(1f, shrinkTo, t);

        if (t < 1f)
            return;

        onArrive?.Invoke();
        onArrive = null;
        Destroy(gameObject);
    }
}
