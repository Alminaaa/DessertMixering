
using UnityEngine;

/// <summary>
/// Autonomous combat companion.
/// Hunts enemies, collects loot and delivers
/// raw desserts to storage.
/// </summary>
[RequireComponent(typeof(ComradeMotor))]
public class MixerComrade : MonoBehaviour
{
    public enum State
    {
        Idle,
        MoveToArea,
        FindTarget,
        Chase,
        Attack,
        CollectLoot,
        MoveToStorage,
        Deposit,
        WaitForStorage
    }

    [Header("Data")]
    [SerializeField] private ComradeData data;

    [Header("Assignment")]
    [SerializeField] private EnemyArea assignedArea;

    [SerializeField] private Transform areaEntryPoint;

    [Header("Storage")]
    [SerializeField] private ComradeStorage storage;

    [SerializeField, Min(0.02f)]
    private float depositInterval = 0.15f;

    [SerializeField, Min(0.1f)]
    private float storageAccessDistance = 0.35f;

    [Header("Loot Collection")]
    [SerializeField, Min(0.1f)]
    private float lootPickupRange = 0.65f;

    [SerializeField, Min(0.1f)]
    private float lootSearchRadius = 8f;

    [Tooltip("Deliver a partial inventory when there are no targets or collectable loot.")]
    [SerializeField]
    private bool deliverWhenAreaEmpty = true;

    [Header("Target Detection")]
    [SerializeField, Min(0.05f)]
    private float searchInterval = 0.25f;

    [SerializeField]
    private LayerMask attackObstacleLayers = 1;

    [Header("Optional Visuals")]
    [SerializeField] private SpriteRenderer itemVisualPrefab;

    [SerializeField] private Transform carryPoint;

    [Header("Runtime Info")]
    [SerializeField] private State currentState;

    [SerializeField] private int carriedItems;

    public State CurrentState => currentState;

    public ComradeData Data => data;

    public EnemyArea AssignedArea => assignedArea;

    public Enemy CurrentTarget { get; private set; }

    public DessertLoot CurrentLoot { get; private set; }

    public ComradeInventory Inventory { get; private set; }

    public bool IsAttacking =>
        CurrentState == State.Attack;

    public float MoveSpeed =>
        data != null ? data.moveSpeed : 0f;

    public int AttackDamage =>
        data != null ? data.attackDamage : 0;

    public float AttackRate =>
        data != null ? data.attackRate : 0f;

    public float AttackRange =>
        data != null ? data.attackRange : 0f;

    public int InventoryCapacity =>
        Inventory != null ? Inventory.Capacity : 0;

    public int CarriedItems =>
        Inventory != null ? Inventory.UsedSpace : 0;

    public bool IsInventoryFull =>
        Inventory != null && Inventory.IsFull;

    private ComradeMotor motor;

    private float attackTimer;
    private float searchTimer;
    private float depositTimer;

    private ContactFilter2D attackFilter;

    private readonly RaycastHit2D[] attackHits =
        new RaycastHit2D[16];

    // ------------------------------------------------ Initialization

    private void Awake()
    {
        motor = GetComponent<ComradeMotor>();

        Inventory = new ComradeInventory(
            data != null
                ? data.inventoryCapacity
                : 10);

        attackFilter = new ContactFilter2D();

        attackFilter.SetLayerMask(
            attackObstacleLayers);

        attackFilter.useTriggers = false;

        currentState = State.Idle;

        if (data == null)
        {
            Debug.LogError(
                $"[MixerComrade] {name}: Missing data.",
                this);
        }

        if (storage == null)
        {
            Debug.LogWarning(
                $"[MixerComrade] {name}: Missing storage.",
                this);
        }
    }

    private void Update()
    {
        if (SaveManager.Instance != null &&
            !SaveManager.Instance.IsLoaded)
        {
            motor.Stop();
            return;
        }

        carriedItems = CarriedItems;

        if (data == null)
        {
            EnterIdle();
            return;
        }

        float dt = Time.deltaTime;

        if (attackTimer > 0f)
            attackTimer -= dt;

        if (IsInventoryFull &&
            !IsDeliveryState())
        {
            EnterMoveToStorage();
        }

        // Delivery can continue even if the enemy
        // area has become unavailable.
        if (!IsDeliveryState() &&
            !HasValidArea())
        {
            if (CarriedItems > 0)
                EnterMoveToStorage();
            else
                EnterIdle();

            return;
        }

        switch (CurrentState)
        {
            case State.Idle:
                EnterMoveToArea();
                break;

            case State.MoveToArea:
                UpdateMoveToArea();
                break;

            case State.FindTarget:
                UpdateFindTarget(dt);
                break;

            case State.Chase:
                UpdateChase();
                break;

            case State.Attack:
                UpdateAttack();
                break;

            case State.CollectLoot:
                UpdateCollectLoot();
                break;

            case State.MoveToStorage:
                UpdateMoveToStorage();
                break;

            case State.Deposit:
                UpdateDeposit(dt);
                break;

            case State.WaitForStorage:
                UpdateWaitForStorage();
                break;
        }

        carriedItems = CarriedItems;
    }

    // ------------------------------------------------ Assignment

    public void AssignArea(
        EnemyArea newArea,
        Transform entryPoint = null)
    {
        assignedArea = newArea;
        areaEntryPoint = entryPoint;

        CurrentTarget = null;
        CurrentLoot = null;

        searchTimer = 0f;

        if (motor != null)
            motor.Stop();

        // Finish the current delivery before
        // starting work in a different area.
        if (CarriedItems > 0)
            EnterMoveToStorage();
        else
            currentState = State.Idle;

        SaveManager.MarkDirty();
    }

    public void AssignStorage(
        ComradeStorage newStorage)
    {
        storage = newStorage;

        if (CarriedItems > 0)
            EnterMoveToStorage();

        SaveManager.MarkDirty();
    }

    private bool HasValidArea()
    {
        return assignedArea != null &&
               assignedArea.isActiveAndEnabled;
    }

    private bool IsDeliveryState()
    {
        return CurrentState == State.MoveToStorage ||
               CurrentState == State.Deposit ||
               CurrentState == State.WaitForStorage;
    }

    // ------------------------------------------------ Area movement

    private void EnterIdle()
    {
        CurrentTarget = null;
        CurrentLoot = null;

        motor.Stop();

        currentState = State.Idle;
    }

    private void EnterMoveToArea()
    {
        CurrentTarget = null;
        CurrentLoot = null;

        currentState = State.MoveToArea;
    }

    private void UpdateMoveToArea()
    {
        if (!HasValidArea())
        {
            EnterIdle();
            return;
        }

        if (assignedArea.Contains(
                transform.position))
        {
            motor.Stop();

            EnterFindTarget();
            return;
        }

        motor.MoveTo(
            GetAreaDestination(),
            MoveSpeed,
            data.arrivalDistance);
    }

    private Vector2 GetAreaDestination()
    {
        if (areaEntryPoint != null &&
            assignedArea != null &&
            assignedArea.Contains(
                areaEntryPoint.position))
        {
            return areaEntryPoint.position;
        }

        return assignedArea != null
            ? (Vector2)assignedArea.Bounds.center
            : (Vector2)transform.position;
    }

    // ------------------------------------------------ Target selection

    private void EnterFindTarget()
    {
        currentState = State.FindTarget;

        CurrentTarget = null;
        CurrentLoot = null;

        searchTimer = 0f;

        motor.Stop();
    }

    private void UpdateFindTarget(float dt)
    {
        if (IsInventoryFull)
        {
            EnterMoveToStorage();
            return;
        }

        if (!assignedArea.Contains(
                transform.position))
        {
            EnterMoveToArea();
            return;
        }

        searchTimer -= dt;

        if (searchTimer > 0f)
            return;

        searchTimer = searchInterval;

        // Collect available loot before attacking
        // another enemy.
        CurrentLoot = FindNearestLoot();

        if (CurrentLoot != null)
        {
            currentState = State.CollectLoot;
            return;
        }

        CurrentTarget = FindNearestEnemy();

        if (CurrentTarget != null)
        {
            currentState = State.Chase;
            return;
        }

        // Avoid holding a partial inventory forever
        // when the area has no available work.
        if (deliverWhenAreaEmpty &&
            CarriedItems > 0)
        {
            EnterMoveToStorage();
        }
    }

    private Enemy FindNearestEnemy()
    {
        Enemy nearest = null;

        float bestDistance = float.MaxValue;

        Vector2 position = transform.position;

        foreach (Enemy enemy in assignedArea.Enemies)
        {
            if (!IsValidTarget(enemy))
                continue;

            float distance =
                ((Vector2)enemy.transform.position -
                    position).sqrMagnitude;

            if (distance >= bestDistance)
                continue;

            bestDistance = distance;
            nearest = enemy;
        }

        return nearest;
    }

    private bool IsValidTarget(Enemy enemy)
    {
        return enemy != null &&
               enemy.isActiveAndEnabled &&
               !enemy.IsDead &&
               enemy.Area == assignedArea &&
               enemy.Data != null &&
               enemy.Data.canBeDamaged;
    }

    // ------------------------------------------------ Combat

    private void UpdateChase()
    {
        if (!IsValidTarget(CurrentTarget))
        {
            EnterFindTarget();
            return;
        }

        Vector2 targetPosition =
            CurrentTarget.transform.position;

        if (motor.IsNear(
                targetPosition,
                AttackRange) &&
            HasClearAttackPath(targetPosition))
        {
            motor.Stop();

            currentState = State.Attack;
            return;
        }

        motor.MoveTo(
            targetPosition,
            MoveSpeed,
            Mathf.Min(
                data.arrivalDistance,
                AttackRange * 0.5f));
    }

    private void UpdateAttack()
    {
        if (!IsValidTarget(CurrentTarget))
        {
            EnterFindTarget();
            return;
        }

        Vector2 targetPosition =
            CurrentTarget.transform.position;

        if (!motor.IsNear(
                targetPosition,
                AttackRange) ||
            !HasClearAttackPath(targetPosition))
        {
            currentState = State.Chase;
            return;
        }

        motor.Stop();

        if (attackTimer > 0f)
            return;

        Enemy target = CurrentTarget;

        target.TakeDamage(
            AttackDamage,
            transform.position);

        attackTimer = data.AttackInterval;

        if (target == null || target.IsDead)
            EnterFindTarget();
    }

    private bool HasClearAttackPath(
        Vector2 targetPosition)
    {
        Vector2 origin = transform.position;

        Vector2 offset = targetPosition - origin;

        float distance = offset.magnitude;

        if (distance <= 0.001f)
            return true;

        int count = Physics2D.Raycast(
            origin,
            offset.normalized,
            attackFilter,
            attackHits,
            distance);

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = attackHits[i].collider;

            if (hit == null)
                continue;

            if (hit.transform.IsChildOf(transform))
                continue;

            if (CurrentTarget != null &&
                hit.transform.IsChildOf(
                    CurrentTarget.transform))
            {
                continue;
            }

            return false;
        }

        return count < attackHits.Length;
    }

    // ------------------------------------------------ Loot collection

    private bool IsValidLoot(DessertLoot loot)
    {
        if (loot == null ||
            !loot.CanBeCollected ||
            loot.Item == null ||
            Inventory.IsFull ||
            !HasValidArea())
        {
            return false;
        }

        // Only collect loot belonging to the
        // assigned area's physical bounds.
        if (!assignedArea.Contains(
                loot.transform.position))
        {
            return false;
        }

        // Do not collect items that cannot
        // be delivered to the assigned storage.
        if (storage == null ||
            !storage.Accepts(loot.Item))
        {
            return false;
        }

        return true;
    }

    private DessertLoot FindNearestLoot()
    {
        DessertLoot nearest = null;

        float bestDistance =
            lootSearchRadius * lootSearchRadius;

        Vector2 position = transform.position;

        foreach (DessertLoot loot in DessertLoot.All)
        {
            if (!IsValidLoot(loot))
                continue;

            float distance =
                ((Vector2)loot.transform.position -
                    position).sqrMagnitude;

            if (distance > bestDistance)
                continue;

            bestDistance = distance;
            nearest = loot;
        }

        return nearest;
    }

    private void UpdateCollectLoot()
    {
        if (IsInventoryFull)
        {
            EnterMoveToStorage();
            return;
        }

        if (!IsValidLoot(CurrentLoot))
        {
            EnterFindTarget();
            return;
        }

        Vector2 position =
            CurrentLoot.transform.position;

        if (!motor.IsNear(
                position,
                lootPickupRange))
        {
            motor.MoveTo(
                position,
                MoveSpeed,
                lootPickupRange * 0.8f);

            return;
        }

        motor.Stop();

        DessertLoot loot = CurrentLoot;

        ItemData collectedItem = loot.Item;

        Vector3 from = loot.transform.position;

        int collected =
            loot.TryCollectByComrade(Inventory);

        CurrentLoot = null;

        if (collected > 0)
        {
            PlayCollectVisual(
                collectedItem,
                from);

            carriedItems = CarriedItems;
        }

        if (IsInventoryFull)
            EnterMoveToStorage();
        else
            EnterFindTarget();
    }

    // ------------------------------------------------ Storage delivery

    private void EnterMoveToStorage()
    {
        CurrentTarget = null;
        CurrentLoot = null;

        depositTimer = 0f;

        currentState = State.MoveToStorage;

        motor.Stop();
    }

    private void UpdateMoveToStorage()
    {
        if (CarriedItems <= 0)
        {
            EnterMoveToArea();
            return;
        }

        if (storage == null ||
            !storage.IsAvailable)
        {
            motor.Stop();

            currentState = State.WaitForStorage;
            return;
        }

        Vector2 destination =
            storage.AccessPosition;

        if (motor.IsNear(
                destination,
                storageAccessDistance))
        {
            motor.Stop();

            depositTimer = 0f;

            currentState = State.Deposit;
            return;
        }

        motor.MoveTo(
            destination,
            MoveSpeed,
            storageAccessDistance * 0.8f);
    }

    // ------------------------------------------------ Deposit

    private ItemData FindDepositableItem()
    {
        if (storage == null)
            return null;

        foreach (var pair in Inventory.Items)
        {
            if (pair.Key != null &&
                pair.Value > 0 &&
                storage.Accepts(pair.Key))
            {
                return pair.Key;
            }
        }

        return null;
    }

    private void UpdateDeposit(float dt)
    {
        motor.Stop();

        if (CarriedItems <= 0)
        {
            EnterMoveToArea();
            return;
        }

        if (storage == null ||
            !storage.IsAvailable)
        {
            currentState = State.WaitForStorage;
            return;
        }

        if (!motor.IsNear(
                storage.AccessPosition,
                storageAccessDistance))
        {
            EnterMoveToStorage();
            return;
        }

        if (storage.FreeSpace <= 0)
        {
            currentState = State.WaitForStorage;
            return;
        }

        depositTimer -= dt;

        if (depositTimer > 0f)
            return;

        ItemData item = FindDepositableItem();

        if (item == null)
        {
            currentState = State.WaitForStorage;
            return;
        }

        // Deposit into storage first.
        // Remove only the amount accepted.
        int deposited = storage.Deposit(item, 1);

        if (deposited <= 0)
        {
            currentState = State.WaitForStorage;
            return;
        }

        Inventory.Remove(item, deposited);

        depositTimer = Mathf.Max(
            0.02f,
            depositInterval);

        SaveManager.MarkDirty();

        PlayDepositVisual(item);

        carriedItems = CarriedItems;

        if (CarriedItems <= 0)
            EnterMoveToArea();
    }

    private void UpdateWaitForStorage()
    {
        motor.Stop();

        if (CarriedItems <= 0)
        {
            EnterMoveToArea();
            return;
        }

        if (storage == null ||
            !storage.IsAvailable ||
            storage.FreeSpace <= 0)
        {
            return;
        }

        if (FindDepositableItem() == null)
            return;

        if (!motor.IsNear(
                storage.AccessPosition,
                storageAccessDistance))
        {
            EnterMoveToStorage();
            return;
        }

        depositTimer = 0f;

        currentState = State.Deposit;
    }

    // ------------------------------------------------ Visuals

    private void PlayCollectVisual(
        ItemData item,
        Vector3 from)
    {
        if (itemVisualPrefab == null ||
            item == null)
        {
            return;
        }

        Transform destination =
            carryPoint != null
                ? carryPoint
                : transform;

        ItemFlyer.Spawn(
            itemVisualPrefab,
            item,
            from,
            destination,
            Vector3.zero,
            0.25f,
            0.3f,
            20,
            0.5f);
    }

    private void PlayDepositVisual(
        ItemData item)
    {
        if (itemVisualPrefab == null ||
            item == null ||
            storage == null)
        {
            return;
        }

        Vector3 from =
            carryPoint != null
                ? carryPoint.position
                : transform.position;

        ItemFlyer.Spawn(
            itemVisualPrefab,
            item,
            from,
            storage.transform,
            Vector3.zero,
            0.25f,
            0.5f,
            20,
            0.6f);
    }

    private void OnDisable()
    {
        if (motor != null)
            motor.Stop();

        CurrentTarget = null;
        CurrentLoot = null;

        currentState = State.Idle;
    }

#if UNITY_EDITOR

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;

        Gizmos.DrawWireSphere(
            transform.position,
            AttackRange);

        Gizmos.color = Color.green;

        Gizmos.DrawWireSphere(
            transform.position,
            lootPickupRange);

        if (assignedArea != null)
        {
            Gizmos.color = Color.cyan;

            Gizmos.DrawLine(
                transform.position,
                GetAreaDestination());
        }

        if (storage != null)
        {
            Gizmos.color = Color.blue;

            Gizmos.DrawLine(
                transform.position,
                storage.AccessPosition);

            Gizmos.DrawWireSphere(
                storage.AccessPosition,
                storageAccessDistance);
        }

        if (CurrentTarget != null)
        {
            Gizmos.color = Color.yellow;

            Gizmos.DrawLine(
                transform.position,
                CurrentTarget.transform.position);
        }
    }

#endif
}
