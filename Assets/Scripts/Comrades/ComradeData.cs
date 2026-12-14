
using UnityEngine;

/// <summary>
/// Shared base stats for Mixer and Carrier comrades.
/// Each comrade type uses its own data asset.
/// </summary>
[CreateAssetMenu(
    fileName = "ComradeData",
    menuName = "Dessert Mixering/Comrade Data")]
public class ComradeData : ScriptableObject
{
    public enum ComradeType
    {
        Mixer,
        Carrier
    }

    [Header("Basic")]
    public string comradeName = "Comrade";

    public ComradeType type = ComradeType.Mixer;

    [Header("Movement")]
    [Min(0.1f)]
    public float moveSpeed = 4.5f;

    [Min(0.05f)]
    public float arrivalDistance = 0.2f;

    [Header("Inventory")]
    [Min(1)]
    public int inventoryCapacity = 10;

    [Header("Combat (Mixer Only)")]
    [Min(1)]
    public int attackDamage = 1;

    [Tooltip("Attacks per second.")]
    [Min(0.1f)]
    public float attackRate = 2f;

    [Min(0.1f)]
    public float attackRange = 1.2f;

    public float AttackInterval =>
        1f / Mathf.Max(0.1f, attackRate);
}
