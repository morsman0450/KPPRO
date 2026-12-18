using Drevenka.Core.Entities;
using Drevenka.Core.Enums;
using Drevenka.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Drevenka.Infrastructure.Seeding;

/// <summary>
/// Počáteční inicializátor realistických syntetických testovacích dat pro předmět PPRO.
/// </summary>
public static class DatabaseSeeder
{
    public static async Task SeedAsync(DrevenkaDbContext context, CancellationToken cancellationToken = default)
    {
        // 1. SKLADY
        if (!await context.Warehouses.AnyAsync(cancellationToken))
        {
            var wHradec = new Warehouse
            {
                Name = "Centrální sklad Hradec Králové",
                Address = "Bratří Čapků 14, 500 02 Hradec Králové",
                IsActive = true
            };
            var wTrebechovice = new Warehouse
            {
                Name = "Sklad Třebechovice pod Orebem (Garáž)",
                Address = "Na Stavísku 88, 503 46 Třebechovice pod Orebem",
                IsActive = true
            };

            await context.Warehouses.AddRangeAsync(new[] { wHradec, wTrebechovice }, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        // 2. KATEGORIE
        if (!await context.Categories.AnyAsync(cancellationToken))
        {
            var catBatolata = new Category { Name = "Pro batolata", Description = "Bezpečné hračky pro nejmenší z přírodního bukového dřeva" };
            var catDarky = new Category { Name = "Dárky do 500 Kč", Description = "Cenově dostupné a oblíbené dárky" };
            var catHlavolamy = new Category { Name = "Hlavolamy a stavebnice", Description = "Rozvoj logického myšlení a jemné motoriky" };
            var catVozidla = new Category { Name = "Dřevěná vozidla a vláčky", Description = "Tradiční mašinky, autíčka a dráhy" };

            await context.Categories.AddRangeAsync(new[] { catBatolata, catDarky, catHlavolamy, catVozidla }, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        // 3. PRODUKTY A PŘIŘAZENÍ DO KATEGORIÍ (M:N)
        if (!await context.Products.AnyAsync(cancellationToken))
        {
            var catBatolata = await context.Categories.FirstAsync(c => c.Name == "Pro batolata", cancellationToken);
            var catDarky = await context.Categories.FirstAsync(c => c.Name == "Dárky do 500 Kč", cancellationToken);
            var catHlavolamy = await context.Categories.FirstAsync(c => c.Name == "Hlavolamy a stavebnice", cancellationToken);
            var catVozidla = await context.Categories.FirstAsync(c => c.Name == "Dřevěná vozidla a vláčky", cancellationToken);

            var p1 = new Product
            {
                Sku = "KACA-CERV",
                Name = "Dřevěná káča (červená)",
                Description = "Klasická ručně točená buková káča s červeným lakem.",
                PurchasePrice = 45.00m,
                SellingPrice = 129.00m,
                MinStockLevel = 10
            };

            var p2 = new Product
            {
                Sku = "KACA-MODR",
                Name = "Dřevěná káča (modrá)",
                Description = "Klasická ručně točená buková káča s modrým lakem.",
                PurchasePrice = 45.00m,
                SellingPrice = 129.00m,
                MinStockLevel = 10
            };

            var p3 = new Product
            {
                Sku = "KOSTKY-50",
                Name = "Dřevěné kostky 50 ks v kyblíku",
                Description = "Sada 50 přírodních a barevných kostek různých tvarů.",
                PurchasePrice = 150.00m,
                SellingPrice = 399.00m,
                MinStockLevel = 5
            };

            var p4 = new Product
            {
                Sku = "VLAC-SET",
                Name = "Dřevěná vláčkodráha s mašinkou",
                Description = "Kolejový ovál s magnetickou mašinkou a dvěma vagónky.",
                PurchasePrice = 280.00m,
                SellingPrice = 649.00m,
                MinStockLevel = 6
            };

            var p5 = new Product
            {
                Sku = "HLAV-JEZEK",
                Name = "Dřevěný ježek v kleci",
                Description = "Tradiční český hlavolam z javorového masivu.",
                PurchasePrice = 90.00m,
                SellingPrice = 249.00m,
                MinStockLevel = 8
            };

            var p6 = new Product
            {
                Sku = "AUTO-HAS",
                Name = "Dřevěné hasičské auto s žebříkem",
                Description = "Robustní hasičské auto s otočným žebříkem pro malé hasiče.",
                PurchasePrice = 180.00m,
                SellingPrice = 450.00m,
                MinStockLevel = 4
            };

            await context.Products.AddRangeAsync(new[] { p1, p2, p3, p4, p5, p6 }, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            // M:N vazby
            var productCategories = new List<ProductCategory>
            {
                new() { ProductId = p1.Id, CategoryId = catBatolata.Id },
                new() { ProductId = p1.Id, CategoryId = catDarky.Id }, // Káča je v obou!

                new() { ProductId = p2.Id, CategoryId = catBatolata.Id },
                new() { ProductId = p2.Id, CategoryId = catDarky.Id },

                new() { ProductId = p3.Id, CategoryId = catBatolata.Id },
                new() { ProductId = p3.Id, CategoryId = catDarky.Id },

                new() { ProductId = p4.Id, CategoryId = catVozidla.Id },

                new() { ProductId = p5.Id, CategoryId = catHlavolamy.Id },
                new() { ProductId = p5.Id, CategoryId = catDarky.Id },

                new() { ProductId = p6.Id, CategoryId = catVozidla.Id },
                new() { ProductId = p6.Id, CategoryId = catDarky.Id }
            };

            await context.ProductCategories.AddRangeAsync(productCategories, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);

            // 4. NASKLADNĚNÍ NA SKLADY A ZÁPIS DO DENÍKU POHYBŮ
            var wHradec = await context.Warehouses.FirstAsync(w => w.Name.Contains("Hradec"), cancellationToken);
            var wTrebechovice = await context.Warehouses.FirstAsync(w => w.Name.Contains("Třebechovice"), cancellationToken);

            var stockItems = new List<StockItem>
            {
                new() { ProductId = p1.Id, WarehouseId = wHradec.Id, PhysicalQuantity = 25, ReservedQuantity = 0 },
                new() { ProductId = p1.Id, WarehouseId = wTrebechovice.Id, PhysicalQuantity = 40, ReservedQuantity = 0 },

                new() { ProductId = p2.Id, WarehouseId = wHradec.Id, PhysicalQuantity = 18, ReservedQuantity = 0 },
                new() { ProductId = p2.Id, WarehouseId = wTrebechovice.Id, PhysicalQuantity = 30, ReservedQuantity = 0 },

                new() { ProductId = p3.Id, WarehouseId = wHradec.Id, PhysicalQuantity = 12, ReservedQuantity = 0 },
                new() { ProductId = p3.Id, WarehouseId = wTrebechovice.Id, PhysicalQuantity = 50, ReservedQuantity = 0 },

                new() { ProductId = p4.Id, WarehouseId = wHradec.Id, PhysicalQuantity = 3, ReservedQuantity = 0 }, // POD MINIMEM (min = 6)
                new() { ProductId = p4.Id, WarehouseId = wTrebechovice.Id, PhysicalQuantity = 2, ReservedQuantity = 0 },

                new() { ProductId = p5.Id, WarehouseId = wHradec.Id, PhysicalQuantity = 15, ReservedQuantity = 0 },
                new() { ProductId = p5.Id, WarehouseId = wTrebechovice.Id, PhysicalQuantity = 0, ReservedQuantity = 0 },

                new() { ProductId = p6.Id, WarehouseId = wHradec.Id, PhysicalQuantity = 2, ReservedQuantity = 0 }, // POD MINIMEM (min = 4)
                new() { ProductId = p6.Id, WarehouseId = wTrebechovice.Id, PhysicalQuantity = 1, ReservedQuantity = 0 }
            };

            await context.StockItems.AddRangeAsync(stockItems, cancellationToken);

            // Počáteční pohyby (Receipt)
            var movements = stockItems.Where(s => s.PhysicalQuantity > 0).Select(s => new StockMovement
            {
                ProductId = s.ProductId,
                SourceWarehouseId = null,
                TargetWarehouseId = s.WarehouseId,
                MovementType = MovementType.Receipt,
                Quantity = s.PhysicalQuantity,
                Timestamp = DateTime.UtcNow.AddDays(-10),
                Note = "Počáteční naskladnění inventury"
            }).ToList();

            await context.StockMovements.AddRangeAsync(movements, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        // 5. ZÁKAZNÍCI
        if (!await context.Customers.AnyAsync(cancellationToken))
        {
            var customers = new List<Customer>
            {
                new()
                {
                    Name = "Jan Novák",
                    Email = "jan.novak@example.cz",
                    Phone = "+420 777 111 222",
                    Address = "Kollárova 12, 530 02 Pardubice"
                },
                new()
                {
                    Name = "Petra Svobodová",
                    Email = "petra.svobodova@example.cz",
                    Phone = "+420 608 333 444",
                    Address = "Dukelská 45, 500 02 Hradec Králové"
                },
                new()
                {
                    Name = "Martin Dvořák",
                    Email = "martin.dvorak@example.cz",
                    Phone = "+420 721 555 666",
                    Address = "Československé armády 102, 500 03 Hradec Králové"
                }
            };

            await context.Customers.AddRangeAsync(customers, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        // 6. UKÁZKOVÁ HISTORICKÁ EXPEDOVANÁ OBJEDNÁVKA (pro okamžitý reporting obratu)
        if (!await context.Orders.AnyAsync(cancellationToken))
        {
            var customer = await context.Customers.FirstAsync(cancellationToken);
            var productKaca = await context.Products.FirstAsync(p => p.Sku == "KACA-CERV", cancellationToken);
            var productKostky = await context.Products.FirstAsync(p => p.Sku == "KOSTKY-50", cancellationToken);
            var wHradec = await context.Warehouses.FirstAsync(w => w.Name.Contains("Hradec"), cancellationToken);

            var demoOrder = new Order
            {
                CustomerId = customer.Id,
                CreatedAt = DateTime.UtcNow.AddDays(-2),
                Status = OrderStatus.Dispatched,
                TotalAmount = (productKaca.SellingPrice * 2) + (productKostky.SellingPrice * 1)
            };

            var items = new List<OrderItem>
            {
                new()
                {
                    Order = demoOrder,
                    ProductId = productKaca.Id,
                    WarehouseId = wHradec.Id,
                    Quantity = 2,
                    UnitPrice = productKaca.SellingPrice
                },
                new()
                {
                    Order = demoOrder,
                    ProductId = productKostky.Id,
                    WarehouseId = wHradec.Id,
                    Quantity = 1,
                    UnitPrice = productKostky.SellingPrice
                }
            };

            demoOrder.Items = items;
            await context.Orders.AddAsync(demoOrder, cancellationToken);

            // Stejně jako skutečná expedice musí demo objednávka změnit i fyzický stav.
            foreach (var item in items)
            {
                var balance = await context.StockItems.SingleAsync(stock => stock.ProductId == item.ProductId
                    && stock.WarehouseId == item.WarehouseId, cancellationToken);
                balance.PhysicalQuantity -= item.Quantity;
            }

            // Auditní pohyb expedice pro demo objednávku
            await context.StockMovements.AddAsync(new StockMovement
            {
                ProductId = productKaca.Id,
                SourceWarehouseId = wHradec.Id,
                TargetWarehouseId = null,
                MovementType = MovementType.Dispatch,
                Quantity = 2,
                Timestamp = DateTime.UtcNow.AddDays(-2),
                Order = demoOrder,
                Note = "Expedice demo objednávky"
            }, cancellationToken);

            await context.StockMovements.AddAsync(new StockMovement
            {
                ProductId = productKostky.Id,
                SourceWarehouseId = wHradec.Id,
                TargetWarehouseId = null,
                MovementType = MovementType.Dispatch,
                Quantity = 1,
                Timestamp = DateTime.UtcNow.AddDays(-2),
                Order = demoOrder,
                Note = "Expedice demo objednávky"
            }, cancellationToken);

            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
