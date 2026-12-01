using SupermercadoSCM.Domain.Entities;
using SupermercadoSCM.Domain.Enums;

namespace SupermercadoSCM.Algorithms;

public sealed record FefoPickAllocation(
    long BatchId,
    string BatchCode,
    DateTime? ExpiryDate,
    decimal PickedQty
);

public sealed record FefoAllocationSummary(
    int MaterialId,
    decimal RequestedQty,
    decimal AllocatedQty,
    decimal DeficitQty,
    bool IsFulfilled,
    IReadOnlyList<FefoPickAllocation> Picks
);

public sealed record EddScheduledOrder(
    ProductionOrder Order,
    int EddSequence,
    DateTime PlannedStart,
    DateTime PlannedEnd,
    bool IsFeasible
);

/// <summary>
/// Montículo Binario Mínimo (Min-Heap) para FEFO: Heapify de Floyd en O(k) y ExtractMin en O(log k).
/// </summary>
public sealed class FefoMinHeap
{
    private readonly List<MaterialBatch> _heap;

    public FefoMinHeap(IEnumerable<MaterialBatch> batches)
    {
        _heap = batches.ToList();
        // Construcción lineal bottom-up de Floyd: O(k)
        for (var i = (_heap.Count / 2) - 1; i >= 0; i--)
        {
            SiftDown(i);
        }
    }

    public int Count => _heap.Count;

    public MaterialBatch ExtractMin()
    {
        if (_heap.Count == 0)
        {
            throw new InvalidOperationException("El Min-Heap FEFO está vacío.");
        }

        var min = _heap[0];
        var last = _heap[^1];
        _heap.RemoveAt(_heap.Count - 1);

        if (_heap.Count > 0)
        {
            _heap[0] = last;
            SiftDown(0);
        }

        return min;
    }

    private void SiftDown(int index)
    {
        var count = _heap.Count;
        while (true)
        {
            var smallest = index;
            var left = (2 * index) + 1;
            var right = (2 * index) + 2;

            if (left < count && CompareFefo(_heap[left], _heap[smallest]) < 0)
            {
                smallest = left;
            }

            if (right < count && CompareFefo(_heap[right], _heap[smallest]) < 0)
            {
                smallest = right;
            }

            if (smallest == index) break;

            (_heap[index], _heap[smallest]) = (_heap[smallest], _heap[index]);
            index = smallest;
        }
    }

    private static int CompareFefo(MaterialBatch a, MaterialBatch b)
    {
        var expA = a.ExpiryDate?.Date ?? DateTime.MaxValue;
        var expB = b.ExpiryDate?.Date ?? DateTime.MaxValue;

        var expCmp = expA.CompareTo(expB);
        if (expCmp != 0) return expCmp;

        var recCmp = a.ReceivedDate.CompareTo(b.ReceivedDate);
        if (recCmp != 0) return recCmp;

        return a.BatchId.CompareTo(b.BatchId);
    }
}

public static class FefoAndEddAlgorithms
{
    /// <summary>
    /// Simulación/Asignación FEFO con Min-Heap (T06, T09): O(k + m log k).
    /// Excluye lotes vencidos, bloqueados, en inspección o sin saldo disponible.
    /// </summary>
    public static FefoAllocationSummary AllocateFefo(
        int materialId,
        decimal requiredQty,
        IEnumerable<MaterialBatch> allBatches,
        DateTime referenceDate)
    {
        var refDay = referenceDate.Date;
        var eligible = allBatches.Where(b =>
            b.MaterialId == materialId &&
            b.QaStatus == BatchQaStatuses.Liberado &&
            b.AvailableQty > 0 &&
            (!b.ExpiryDate.HasValue || b.ExpiryDate.Value.Date > refDay));

        var heap = new FefoMinHeap(eligible);
        var remaining = Math.Round(requiredQty, 4);
        var picks = new List<FefoPickAllocation>();

        while (remaining > 0m && heap.Count > 0)
        {
            var batch = heap.ExtractMin();
            var take = Math.Min(batch.AvailableQty, remaining);
            picks.Add(new FefoPickAllocation(batch.BatchId, batch.BatchCode, batch.ExpiryDate, Math.Round(take, 4)));
            remaining = Math.Round(remaining - take, 4);
        }

        var allocated = Math.Round(requiredQty - remaining, 4);
        return new FefoAllocationSummary(
            materialId,
            Math.Round(requiredQty, 4),
            allocated,
            Math.Max(0m, remaining),
            remaining <= 0m,
            picks
        );
    }

    /// <summary>
    /// Programación EDD (Earliest Due Date) con capacidad finita por línea (T05): O(o log o).
    /// </summary>
    public static IReadOnlyList<EddScheduledOrder> ScheduleEdd(
        IEnumerable<ProductionOrder> orders,
        IEnumerable<ProductionLine> lines,
        DateTime referenceDate)
    {
        var lineIndex = new HashIndex<int, ProductionLine>(lines, l => l.LineId);
        var active = orders
            .Where(o => o.Status != ProductionStatuses.Terminada && o.Status != ProductionStatuses.Cancelada)
            .ToList();

        // Ordenamiento EDD O(o log o): DueDate más cercana -> Prioridad (1 es más alta que 5) -> OpCode
        active.Sort((a, b) =>
        {
            var dueCmp = a.DueDate.Date.CompareTo(b.DueDate.Date);
            if (dueCmp != 0) return dueCmp;

            var prioCmp = a.Priority.CompareTo(b.Priority);
            if (prioCmp != 0) return prioCmp;

            return string.Compare(a.OpCode, b.OpCode, StringComparison.OrdinalIgnoreCase);
        });

        var lineNextAvailableDate = new Dictionary<int, DateTime>();
        var startRef = referenceDate.Date;
        var scheduled = new List<EddScheduledOrder>(active.Count);

        for (var i = 0; i < active.Count; i++)
        {
            var po = active[i];
            var line = lineIndex.GetOrDefault(po.LineId);
            var dailyCap = line is { DailyCapacityUnits: > 0 } ? line.DailyCapacityUnits : 1000m;
            var durationDays = Math.Max(1, (int)Math.Ceiling(po.PlannedQty / dailyCap));

            var start = lineNextAvailableDate.GetValueOrDefault(po.LineId, startRef);
            var end = start.AddDays(durationDays);
            lineNextAvailableDate[po.LineId] = end;

            var isFeasible = end.Date <= po.DueDate.Date;
            scheduled.Add(new EddScheduledOrder(po, i + 1, start, end, isFeasible));
        }

        return scheduled;
    }

    /// <summary>
    /// Generación de código logístico estándar GS1 SSCC-18 con dígito verificador Mod-10: O(1).
    /// </summary>
    public static string GenerateGs1Sscc18(long serialNumber, char extensionDigit = '0', string companyPrefix = "7750123")
    {
        var serialLength = 17 - 1 - companyPrefix.Length;
        var serialPart = Math.Abs(serialNumber).ToString().PadLeft(serialLength, '0');
        if (serialPart.Length > serialLength)
        {
            serialPart = serialPart[^serialLength..];
        }

        var body17 = $"{extensionDigit}{companyPrefix}{serialPart}";
        var sum = 0;

        for (var i = 0; i < body17.Length; i++)
        {
            var digit = body17[body17.Length - 1 - i] - '0';
            sum += (i % 2 == 0) ? (digit * 3) : digit;
        }

        var checkDigit = (10 - (sum % 10)) % 10;
        return $"{body17}{checkDigit}";
    }

    public static bool IsValidSscc18(string sscc)
    {
        if (string.IsNullOrWhiteSpace(sscc) || sscc.Length != 18 || !sscc.All(char.IsDigit))
        {
            return false;
        }

        var expected = GenerateGs1Sscc18(
            long.Parse(sscc.Substring(8, 9)),
            sscc[0],
            sscc.Substring(1, 7)
        );
        return sscc == expected;
    }
}
