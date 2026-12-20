using V = Ritsu.Analyzers.Tests.Verifier<Ritsu.Analyzers.Rules.QueryInLoopAnalyzer>;

namespace Ritsu.Analyzers.Tests;

public class QueryInLoopAnalyzerTests
{
    /// <summary>Just enough of EF Core for the analyzer: DbContext, DbSet and the async extensions.</summary>
    private const string EfStub = """
        namespace Microsoft.EntityFrameworkCore
        {
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Linq;
            using System.Linq.Expressions;
            using System.Threading.Tasks;

            public class DbContext
            {
                public int SaveChanges() => 0;
                public Task<int> SaveChangesAsync() => Task.FromResult(0);
                public void Add(object entity) { }
            }

            public abstract class DbSet<T> : IQueryable<T> where T : class
            {
                public Type ElementType => typeof(T);
                public Expression Expression => throw null!;
                public IQueryProvider Provider => throw null!;
                public IEnumerator<T> GetEnumerator() => throw null!;
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
                public T? Find(params object[] keys) => null;
                public void Add(T entity) { }
            }

            public static class EntityFrameworkQueryableExtensions
            {
                public static Task<List<T>> ToListAsync<T>(this IQueryable<T> source) => Task.FromResult(new List<T>());
                public static Task<T?> FirstOrDefaultAsync<T>(this IQueryable<T> source, Expression<Func<T, bool>> predicate) => Task.FromResult<T?>(default);
            }
        }

        namespace App
        {
            using Microsoft.EntityFrameworkCore;

            public class User { public int Id; public string Name = ""; public int GroupId; }
            public class Order { public int Id; public int UserId; public User? User; }

            public class AppDb : DbContext
            {
                public DbSet<User> Users { get; } = null!;
                public DbSet<Order> Orders { get; } = null!;
            }
        }
        """;

    [Fact]
    public Task Reports_queries_inside_loops() => V.VerifyAsync(EfStub + """

        namespace App
        {
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;

            class Service(AppDb db)
            {
                void Foreach(List<Order> orders)
                {
                    foreach (var order in orders)
                    {
                        order.User = {|DB001:db.Users.First(u => u.Id == order.UserId)|};
                    }
                }

                async Task Async(int[] ids)
                {
                    for (var i = 0; i < ids.Length; i++)
                    {
                        var user = await {|DB001:db.Users.FirstOrDefaultAsync(u => u.Id == ids[i])|};
                    }
                }

                void While(Queue<int> queue)
                {
                    while (queue.Count > 0)
                    {
                        var exists = {|DB001:db.Orders.Any(o => o.Id == queue.Dequeue())|};
                    }
                }

                List<string> Lambda(int[] ids) =>
                    ids.Select(id => {|DB001:db.Users.Find(id)|}!.Name).ToList();

                void ForEachMethod(List<int> ids) =>
                    ids.ForEach(id => {|DB001:db.Orders.Where(o => o.UserId == id).ToList()|});

                async Task Save(List<User> users)
                {
                    foreach (var user in users)
                    {
                        db.Add(user);
                        await {|DB001:db.SaveChangesAsync()|};
                    }
                }

                void Condition()
                {
                    for (var i = 0; i < {|DB001:db.Users.Count()|}; i++) { }
                }
            }
        }
        """);

    [Fact]
    public Task Ignores_queries_that_run_once() => V.VerifyAsync(EfStub + """

        namespace App
        {
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;

            class Service(AppDb db)
            {
                async Task Once(List<User> users)
                {
                    var ids = users.Select(u => u.Id).ToList();
                    var orders = await db.Orders.Where(o => ids.Contains(o.UserId)).ToListAsync();

                    foreach (var order in db.Orders.Where(o => o.UserId > 0).ToList())
                    {
                        var name = users.First(u => u.Id == order.UserId).Name;   // in-memory list
                    }

                    foreach (var user in users) db.Add(user);
                    await db.SaveChangesAsync();
                }

                // Translated to one SQL query
                List<int> Counts() => db.Users.Select(u => db.Orders.Count(o => o.UserId == u.Id)).ToList();
            }
        }
        """);
}
