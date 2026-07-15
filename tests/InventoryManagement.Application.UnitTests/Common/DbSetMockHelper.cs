using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;

namespace InventoryManagement.Application.UnitTests.Common;

/// <summary>
/// Creates NSubstitute stubs of <see cref="DbSet{T}"/> backed by an in-memory
/// <see cref="List{T}"/>.
///
/// EF Core async LINQ extensions (<c>AnyAsync</c>, <c>FirstOrDefaultAsync</c>, …)
/// require an <see cref="IAsyncQueryProvider"/> on the underlying queryable.
/// <see cref="TestAsyncEnumerable{T}"/> wraps a plain list with a custom
/// <see cref="IAsyncQueryProvider"/> so those extensions execute in memory
/// without touching a real database.
/// </summary>
internal static class DbSetMockHelper
{
    /// <summary>
    /// Returns a stubbed <see cref="DbSet{T}"/> whose queryable surface is backed
    /// by <paramref name="data"/>.  EF Core async extensions work normally against
    /// this stub.
    /// </summary>
    internal static DbSet<T> Create<T>(List<T> data) where T : class
    {
        var asyncEnumerable = new TestAsyncEnumerable<T>(data);
        var queryable       = (IQueryable<T>)asyncEnumerable;

        var dbSet = Substitute.For<DbSet<T>, IQueryable<T>>();

        ((IQueryable<T>)dbSet).Provider.Returns(queryable.Provider);
        ((IQueryable<T>)dbSet).Expression.Returns(queryable.Expression);
        ((IQueryable<T>)dbSet).ElementType.Returns(queryable.ElementType);
        ((IQueryable<T>)dbSet).GetEnumerator().Returns(queryable.GetEnumerator());

        return dbSet;
    }
}

/// <summary>
/// Custom <see cref="IAsyncQueryProvider"/> that delegates expression evaluation
/// to an inner LINQ-to-objects provider and wraps the result in a completed
/// <see cref="Task{T}"/> so EF Core's async extensions can consume it.
/// </summary>
internal sealed class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    internal TestAsyncQueryProvider(IQueryProvider inner) => _inner = inner;

    public IQueryable CreateQuery(Expression expression)
        => new TestAsyncEnumerable<TEntity>(expression);

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
        => new TestAsyncEnumerable<TElement>(expression);

    public object? Execute(Expression expression) => _inner.Execute(expression);

    public TResult Execute<TResult>(Expression expression)
        => _inner.Execute<TResult>(expression);

    public IAsyncEnumerable<TResult> ExecuteAsync<TResult>(Expression expression)
        => new TestAsyncEnumerable<TResult>(expression);

    /// <summary>
    /// EF Core calls this overload for <c>AnyAsync</c>, <c>CountAsync</c>, etc.
    /// <typeparamref name="TResult"/> is always <c>Task&lt;T&gt;</c>.
    /// We evaluate the expression synchronously and wrap it with
    /// <see cref="Task.FromResult{T}"/> to satisfy the async contract.
    /// </summary>
    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken)
    {
        // TResult == Task<bool> for AnyAsync, Task<TEntity?> for FirstOrDefaultAsync, etc.
        var innerResultType = typeof(TResult).GetGenericArguments()[0];

        var executeMethod = typeof(IQueryProvider)
            .GetMethods()
            .Single(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod)
            .MakeGenericMethod(innerResultType);

        var syncResult = executeMethod.Invoke(_inner, new object[] { expression });

        var fromResult = typeof(Task)
            .GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(innerResultType)
            .Invoke(null, new[] { syncResult });

        return (TResult)fromResult!;
    }
}

/// <summary>
/// An <see cref="EnumerableQuery{T}"/> that additionally implements
/// <see cref="IAsyncEnumerable{T}"/> and overrides the LINQ provider with
/// <see cref="TestAsyncQueryProvider{T}"/> so EF Core async extensions work.
/// </summary>
internal sealed class TestAsyncEnumerable<T>
    : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    internal TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
    internal TestAsyncEnumerable(Expression expression)     : base(expression)  { }

    // Intercept the provider so EF Core gets our IAsyncQueryProvider.
    // EnumerableQuery<T> implements IQueryProvider, so `this` can be passed as the inner.
    IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
}

internal sealed class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;

    internal TestAsyncEnumerator(IEnumerator<T> inner) => _inner = inner;

    public T Current => _inner.Current;

    public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(_inner.MoveNext());

    public ValueTask DisposeAsync()
    {
        _inner.Dispose();
        return ValueTask.CompletedTask;
    }
}
