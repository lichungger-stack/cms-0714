using System.Data;
using Dapper;

namespace CMS.API.Infrastructure;

/// <summary>
/// Maps SQL Server <c>date</c> ↔ <see cref="DateOnly"/> for Dapper (first needed by
/// Course.ScheduleOn / ScheduleOff). Registering the handler explicitly keeps the mapping
/// deterministic regardless of what the Dapper / SqlClient versions do natively.
/// Dapper registers the <c>DateOnly?</c> variant automatically alongside this one.
/// </summary>
public sealed class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        parameter.DbType = DbType.Date;
        parameter.Value = value.ToDateTime(TimeOnly.MinValue);
    }

    public override DateOnly Parse(object value) => value switch
    {
        DateOnly d => d,
        DateTime dt => DateOnly.FromDateTime(dt),
        string s => DateOnly.Parse(s),
        _ => throw new DataException($"Cannot convert {value?.GetType().Name ?? "null"} to DateOnly."),
    };
}
