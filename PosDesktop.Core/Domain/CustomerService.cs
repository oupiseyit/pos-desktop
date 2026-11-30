using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

public sealed record CustomerRow(Guid Id, string Name, string? Phone, string? Email, int Sales);

/// <summary>Customer search + quick create (A4). The B7 customers page extends this in step 8.</summary>
public sealed class CustomerService(PosDb db)
{
    public List<CustomerRow> Search(string? query, int take = 50)
    {
        var q = db.Customers.AsQueryable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var like = $"%{query.Trim()}%";
            q = q.Where(c => EF.Functions.Like(c.Name, like) || EF.Functions.Like(c.Phone, like) || EF.Functions.Like(c.Email, like));
        }
        return q.OrderBy(c => c.Name).Take(take)
            .Select(c => new CustomerRow(c.Id, c.Name, c.Phone, c.Email,
                db.Sales.Count(s => s.CustomerId == c.Id && s.Status == SaleStatus.Completed)))
            .ToList();
    }

    /// <summary>Needs only a name; phone is optional but unique.</summary>
    public Customer Create(string name, string? phone, string? email = null)
    {
        var c = new Customer
        {
            Name = Input.Required("Name", name, 200),
            Phone = Input.Optional("Phone", phone, 40),
            Email = Input.Optional("Email", email, 200),
        };
        if (c.Phone is not null && db.Customers.FirstOrDefault(x => x.Phone == c.Phone) is { } other)
            throw new ValidationException($"Phone already used by {other.Name}");
        db.Customers.Add(c);
        db.SaveChanges();
        return c;
    }
}
