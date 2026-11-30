using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

/// <summary>A customer with completed-sales stats (cancelled/voided sales don't count).</summary>
public sealed record CustomerRow(Guid Id, string Name, string? Phone, string? Email, int Sales, decimal TotalSpent = 0);

/// <summary>Customers: search + quick create (A4, any role), manage + history (B7, manager). Port of pos-system routes/customers.ts.</summary>
public sealed class CustomerService(PosDb db)
{
    public List<CustomerRow> Search(string? query, int take = 500)
    {
        var q = db.Customers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var like = $"%{query.Trim()}%";
            q = q.Where(c => EF.Functions.Like(c.Name, like) || EF.Functions.Like(c.Phone, like) || EF.Functions.Like(c.Email, like));
        }
        return q.OrderBy(c => c.Name).Take(take)
            .Select(c => new CustomerRow(c.Id, c.Name, c.Phone, c.Email,
                db.Sales.Count(s => s.CustomerId == c.Id && s.Status == SaleStatus.Completed),
                db.Sales.Where(s => s.CustomerId == c.Id && s.Status == SaleStatus.Completed).Sum(s => s.Total)))
            .ToList();
    }

    public Customer Get(Guid id) => db.Customers.Find(id) ?? throw new ValidationException("Customer not found");

    /// <summary>Needs only a name; phone is optional but unique.</summary>
    public Customer Create(string name, string? phone, string? email = null, string? notes = null)
    {
        var c = new Customer { Name = "" };
        Apply(c, name, phone, email, notes);
        db.Customers.Add(c);
        db.SaveChanges();
        return c;
    }

    public Customer Update(User actor, Guid id, string name, string? phone, string? email, string? notes)
    {
        RequireManager(actor);
        var c = Get(id);
        Apply(c, name, phone, email, notes);
        db.SaveChanges();
        return c;
    }

    /// <summary>CUST-1: a customer with sales can't be deleted (edit them instead).</summary>
    public void Delete(User actor, Guid id)
    {
        RequireManager(actor);
        var c = Get(id);
        if (db.Sales.Any(s => s.CustomerId == id)) throw new ValidationException("Customer has sales, so they can't be deleted");
        db.Customers.Remove(c);
        db.SaveChanges();
    }

    void Apply(Customer c, string name, string? phone, string? email, string? notes)
    {
        var n = Input.Required("Name", name, 200);
        var p = Input.Optional("Phone", phone, 40);
        var e = Input.Optional("Email", email, 200);
        if (e is not null) AuthService.ValidateEmail(e);
        if (p is not null && db.Customers.FirstOrDefault(x => x.Phone == p && x.Id != c.Id) is { } other)
            throw new ValidationException($"Phone already used by {other.Name}");
        c.Name = n;
        c.Phone = p;
        c.Email = e?.ToLowerInvariant();
        c.Notes = Input.Optional("Notes", notes);
    }

    static void RequireManager(User actor)
    {
        if (actor.Role < Role.Manager) throw new UnauthorizedAccessException("Manager role required");
    }
}
