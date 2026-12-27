using System;
using System.Globalization;
using System.Collections.Generic;

namespace FunctionalCore.Examples;

// EX-07, synchronous validation of finite input.
public sealed record ImportRow(int Number, string? Quantity);
public sealed record RowError(int RowNumber, string Message);
public sealed record ValidatedRow
{
    private ValidatedRow(int number, int quantity)
    {
        Number = number;
        Quantity = quantity;
    }

    public int Number { get; }
    public int Quantity { get; }

    public static Result<ValidatedRow, RowError> Create(ImportRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!int.TryParse(row.Quantity, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity))
            return Result<ValidatedRow, RowError>.Failure(new RowError(row.Number, "Enter a whole quantity."));
        if (quantity < 0)
            return Result<ValidatedRow, RowError>.Failure(new RowError(row.Number, "Quantity must be nonnegative."));

        return Result<ValidatedRow, RowError>.Success(new ValidatedRow(row.Number, quantity));
    }
}

public static class ImportBatch
{
    public static Result<IReadOnlyList<ValidatedRow>, RowError> FailFast(IEnumerable<ImportRow> rows,
        Action<IReadOnlyList<ValidatedRow>> save) => rows.Traverse(ValidatedRow.Create).Tap(save);

    public static Result<IReadOnlyList<ValidatedRow>, NonEmptyErrors<RowError>> CollectAll(IEnumerable<ImportRow> rows,
        Action<IReadOnlyList<ValidatedRow>> save) => rows.TraverseAll(ValidatedRow.Create).Tap(save);
}
