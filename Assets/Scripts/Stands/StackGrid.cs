using System;
using TMPro;
using UnityEngine;

/// <summary>
/// How a pile of desserts is laid out at its start point:
/// rows of "Columns" side by side, "Rows" rows from front to back (one layer),
/// then the next layer goes on top. Columns x Rows x Layers desserts are shown at most
/// (5 x 3 x 3 = 45); beyond that only the number grows (Overflow Label).
/// Used by OvenStand (cooked desserts) and CounterStand.
/// </summary>
[Serializable]
public class StackGrid
{
    [Tooltip("Desserts side by side in one row.")]
    [Min(1)] public int columns = 5;

    [Tooltip("Rows in one layer, from front to back.")]
    [Min(1)] public int rows = 3;

    [Tooltip("Layers on top of each other.")]
    [Min(1)] public int layers = 3;

    [Tooltip("Step from one dessert to the next in a row.")]
    public Vector2 columnSpacing = new Vector2(0.3f, 0f);

    [Tooltip("Step from one row to the next (back rows are drawn behind the front ones).")]
    public Vector2 rowSpacing = new Vector2(0f, 0.15f);

    [Tooltip("Step from one layer to the next one on top.")]
    public Vector2 layerSpacing = new Vector2(0f, 0.25f);

    [Tooltip("ON: the row is centered on the start point. OFF: it starts at the point and goes right.")]
    public bool centerRows = true;

    [Tooltip("Optional: shows the total number when there are more desserts than places.")]
    public TMP_Text overflowLabel;

    public int PerLayer => columns * rows;
    public int MaxVisible => columns * rows * layers;

    /// <summary>Offset of the dessert at this place from the start point.</summary>
    public Vector3 GetOffset(int index)
    {
        index = Mathf.Max(0, index);

        int layer = index / PerLayer;
        int inLayer = index % PerLayer;
        int row = inLayer / columns;
        int column = inLayer % columns;

        float x = centerRows ? column - (columns - 1) * 0.5f : column;

        return (Vector3)(columnSpacing * x + rowSpacing * row + layerSpacing * layer);
    }

    /// <summary>Upper layers in front of lower ones; in a layer, front rows in front of back rows.</summary>
    public int GetSortingOffset(int index)
    {
        index = Mathf.Max(0, index);

        int layer = index / PerLayer;
        int row = (index % PerLayer) / columns;

        return layer * (rows + 1) + (rows - 1 - row);
    }

    /// <summary>Shows the total only when it is more than the places.</summary>
    public void UpdateOverflowLabel(int count)
    {
        if (overflowLabel == null)
            return;

        bool show = count > MaxVisible;

        if (overflowLabel.gameObject.activeSelf != show)
            overflowLabel.gameObject.SetActive(show);

        if (show)
            overflowLabel.text = count.ToString();
    }
}
