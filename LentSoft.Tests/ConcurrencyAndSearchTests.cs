using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using LentSoft.Web.Data;
using LentSoft.Web.Models.Entities;
using LentSoft.Web.Services;
using Xunit;

namespace LentSoft.Tests;

public class ConcurrencyAndSearchTests : IDisposable
{
    private readonly string _dbName;
    private readonly string _connectionString;
    private readonly DbContextOptions<LentSoftDbContext> _dbOptions;

    public ConcurrencyAndSearchTests()
    {
        _dbName = $"LentSoft_Tests_{Guid.NewGuid():N}";
        _connectionString = $"Server=(localdb)\\mssqllocaldb;Database={_dbName};Trusted_Connection=True;MultipleActiveResultSets=true;";
        _dbOptions = new DbContextOptionsBuilder<LentSoftDbContext>()
            .UseSqlServer(_connectionString)
            .Options;

        using var ctx = new LentSoftDbContext(_dbOptions);
        ctx.Database.EnsureCreated();
    }

    public void Dispose()
    {
        try
        {
            using var ctx = new LentSoftDbContext(_dbOptions);
            ctx.Database.EnsureDeleted();
        }
        catch
        {
            // Ignorar si ya fue eliminada
        }
    }

    private LentSoftDbContext CreateContext() => new(_dbOptions);

    private sealed class FakePasarelaPagoService : IPasarelaPagoService
    {
        public Task<ResultadoTransaccionDTO> ProcesarPagoTarjetaAsync(TarjetaPagoDTO dto) =>
            Task.FromResult(new ResultadoTransaccionDTO
            {
                Exitoso = true,
                Mensaje = "Pago aprobado en simulación"
            });

        public string DetectarMarcaTarjeta(string numeroTarjeta) => "Visa";
        public bool ValidarAlgoritmoLuhn(string numeroTarjeta) => true;
    }

    private async Task<(int ProductId, List<int> UserIds)> SeedConcurrentScenarioAsync(int stock, int userCount)
    {
        await using var ctx = CreateContext();

        var product = new Product
        {
            Nombre = $"Montura Test {Guid.NewGuid():N}"[..24],
            Categoria = "monturas",
            Marca = "Ray-Ban",
            Precio = 350000m,
            StockLocal = stock,
            StockBodega = 0,
            Stock = stock,
            Activo = stock > 0
        };
        ctx.Products.Add(product);

        var users = new List<User>();
        for (int i = 0; i < userCount; i++)
        {
            var u = new User
            {
                Nombre = $"User{i}",
                Apellido = "Test",
                Email = $"user{i}_{Guid.NewGuid():N}@test.local",
                NumeroDocumento = Guid.NewGuid().ToString("N")[..12],
                PasswordHash = "hash",
                Role = "usuario",
                Activo = true
            };
            users.Add(u);
            ctx.Users.Add(u);
        }

        await ctx.SaveChangesAsync();

        foreach (var u in users)
        {
            var cart = new Cart { UserId = u.Id };
            ctx.Carts.Add(cart);
            await ctx.SaveChangesAsync();

            ctx.CartItems.Add(new CartItem
            {
                CartId = cart.Id,
                ProductId = product.Id,
                Cantidad = 1,
                PrecioUnitario = product.Precio
            });
        }

        await ctx.SaveChangesAsync();
        return (product.Id, users.Select(u => u.Id).ToList());
    }

    private static CheckoutConfirmRequest BuildValidRequest() => new()
    {
        NumeroTarjeta = "4111111111111111",
        NombreTarjeta = "Tester",
        Expiracion = "12/30",
        Cvv = "123",
        DireccionEnvio = "Calle 123 #45-67"
    };

    [Fact]
    public async Task CompraConcurrente_UltimaUnidad_SoloUnaOrdenCreadaYStockEnCero()
    {
        var (productId, userIds) = await SeedConcurrentScenarioAsync(stock: 1, userCount: 2);

        var t1 = Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new CheckoutService(ctx, new FakePasarelaPagoService(), NullLogger<CheckoutService>.Instance);
            return await svc.ConfirmarCompraAsync(userIds[0], BuildValidRequest());
        });

        var t2 = Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new CheckoutService(ctx, new FakePasarelaPagoService(), NullLogger<CheckoutService>.Instance);
            return await svc.ConfirmarCompraAsync(userIds[1], BuildValidRequest());
        });

        var results = await Task.WhenAll(t1, t2);
        var successes = results.Count(r => r.Success);
        var outOfStock = results.Count(r => r.Status == CheckoutStatus.OutOfStock);

        Assert.Equal(1, successes);
        Assert.Equal(1, outOfStock);

        var loser = results.First(r => !r.Success);
        Assert.Contains("ya no tiene stock disponible", loser.Message);

        await using var verifyCtx = CreateContext();
        var prod = await verifyCtx.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
        Assert.Equal(0, prod.Stock);
        Assert.True(prod.Stock >= 0);

        var ordersCount = await verifyCtx.Orders.CountAsync(o => o.OrderItems.Any(oi => oi.ProductId == productId));
        Assert.Equal(1, ordersCount);
    }

    [Fact]
    public async Task CompraConcurrente_Repeticion50Veces_SinCondicionDeCarrera()
    {
        for (int i = 0; i < 50; i++)
        {
            var (productId, userIds) = await SeedConcurrentScenarioAsync(stock: 1, userCount: 2);

            var tasks = userIds.Select(uid => Task.Run(async () =>
            {
                await using var ctx = CreateContext();
                var svc = new CheckoutService(ctx, new FakePasarelaPagoService(), NullLogger<CheckoutService>.Instance);
                return await svc.ConfirmarCompraAsync(uid, BuildValidRequest());
            })).ToArray();

            var results = await Task.WhenAll(tasks);

            Assert.Equal(1, results.Count(r => r.Success));
            Assert.Equal(1, results.Count(r => r.Status == CheckoutStatus.OutOfStock));

            await using var verifyCtx = CreateContext();
            var prod = await verifyCtx.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
            Assert.Equal(0, prod.Stock);
            var ordersCount = await verifyCtx.Orders.CountAsync(o => o.OrderItems.Any(oi => oi.ProductId == productId));
            Assert.Equal(1, ordersCount);
        }
    }

    [Fact]
    public async Task CompraConcurrente_Stock5Y10Compradores_Exactamente5ExitosYStockCero()
    {
        var (productId, userIds) = await SeedConcurrentScenarioAsync(stock: 5, userCount: 10);

        var tasks = userIds.Select(uid => Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new CheckoutService(ctx, new FakePasarelaPagoService(), NullLogger<CheckoutService>.Instance);
            return await svc.ConfirmarCompraAsync(uid, BuildValidRequest());
        })).ToArray();

        var results = await Task.WhenAll(tasks);
        Assert.Equal(5, results.Count(r => r.Success));
        Assert.Equal(5, results.Count(r => r.Status == CheckoutStatus.OutOfStock));

        await using var verifyCtx = CreateContext();
        var prod = await verifyCtx.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
        Assert.Equal(0, prod.Stock);
        Assert.True(prod.Stock >= 0);
    }

    [Fact]
    public async Task CompraConDosProductos_SegundoSinStock_RollbackCompleto()
    {
        await using var ctx = CreateContext();
        var p1 = new Product { Nombre = "Gafa Uno", Categoria = "monturas", Precio = 100000m, StockLocal = 3, Stock = 3, Activo = true };
        var p2 = new Product { Nombre = "Gafa Dos", Categoria = "monturas", Precio = 200000m, StockLocal = 0, Stock = 0, Activo = true };
        var user = new User { Nombre = "Roll", Apellido = "Back", Email = $"rb_{Guid.NewGuid():N}@test.local", NumeroDocumento = Guid.NewGuid().ToString("N")[..12], PasswordHash = "h", Role = "usuario", Activo = true };
        ctx.Products.AddRange(p1, p2);
        ctx.Users.Add(user);
        await ctx.SaveChangesAsync();

        var cart = new Cart { UserId = user.Id };
        ctx.Carts.Add(cart);
        await ctx.SaveChangesAsync();

        ctx.CartItems.AddRange(
            new CartItem { CartId = cart.Id, ProductId = p1.Id, Cantidad = 1, PrecioUnitario = p1.Precio },
            new CartItem { CartId = cart.Id, ProductId = p2.Id, Cantidad = 1, PrecioUnitario = p2.Precio }
        );
        await ctx.SaveChangesAsync();

        var svc = new CheckoutService(ctx, new FakePasarelaPagoService(), NullLogger<CheckoutService>.Instance);
        var res = await svc.ConfirmarCompraAsync(user.Id, BuildValidRequest());

        Assert.Equal(CheckoutStatus.OutOfStock, res.Status);

        await using var verifyCtx = CreateContext();
        var p1After = await verifyCtx.Products.AsNoTracking().FirstAsync(p => p.Id == p1.Id);
        Assert.Equal(3, p1After.Stock); // No se descontó el primero
        Assert.Equal(0, await verifyCtx.Orders.CountAsync(o => o.UserId == user.Id));
    }

    [Fact]
    public async Task DobleEnvioSimultaneoMismoUsuario_CreaUnaSolaOrden()
    {
        var (productId, userIds) = await SeedConcurrentScenarioAsync(stock: 5, userCount: 1);
        var uid = userIds[0];

        var t1 = Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new CheckoutService(ctx, new FakePasarelaPagoService(), NullLogger<CheckoutService>.Instance);
            return await svc.ConfirmarCompraAsync(uid, BuildValidRequest());
        });

        var t2 = Task.Run(async () =>
        {
            await using var ctx = CreateContext();
            var svc = new CheckoutService(ctx, new FakePasarelaPagoService(), NullLogger<CheckoutService>.Instance);
            return await svc.ConfirmarCompraAsync(uid, BuildValidRequest());
        });

        var results = await Task.WhenAll(t1, t2);
        Assert.Equal(1, results.Count(r => r.Success));

        await using var verifyCtx = CreateContext();
        Assert.Equal(1, await verifyCtx.Orders.CountAsync(o => o.UserId == uid));
        var prod = await verifyCtx.Products.AsNoTracking().FirstAsync(p => p.Id == productId);
        Assert.Equal(4, prod.Stock);
    }

    [Fact]
    public async Task BusquedaTienda_NombreMarcaCaseInsensitiveYComodines()
    {
        await using var ctx = CreateContext();
        var p1 = new Product { Nombre = "Aviator Classic UniqueTest", Marca = "Ray-Ban", Categoria = "lentes-sol", Precio = 600000m, Stock = 5, StockLocal = 5, Activo = true };
        var p2 = new Product { Nombre = "Wayfarer 100%_Especial[Pro]", Marca = "Ray-Ban", Categoria = "lentes-sol", Precio = 650000m, Stock = 5, StockLocal = 5, Activo = true };
        var p3 = new Product { Nombre = "Holbrook Sport UniqueTest", Marca = "Oakley", Categoria = "lentes-sol", Precio = 550000m, Stock = 5, StockLocal = 5, Activo = true };
        ctx.Products.AddRange(p1, p2, p3);
        await ctx.SaveChangesAsync();

        var service = new ProductService(ctx);

        // a) Nombre parcial
        var byName = await service.FilterAsync(null, null, null, "Aviator Classic UniqueTest");
        Assert.Single(byName);
        Assert.Equal("Aviator Classic UniqueTest", byName[0].Nombre);

        // b) Por marca "Ray-Ban" -> incluye los productos de marca Ray-Ban y excluye Oakley
        var byBrand = await service.FilterAsync(null, null, null, "Ray-Ban");
        Assert.Contains(byBrand, p => p.Id == p1.Id);
        Assert.Contains(byBrand, p => p.Id == p2.Id);
        Assert.DoesNotContain(byBrand, p => p.Id == p3.Id);

        // c) Texto inexistente
        var emptyRes = await service.FilterAsync(null, null, null, "xyz123");
        Assert.Empty(emptyRes);

        // d) Case-insensitive
        var lower = await service.FilterAsync(null, null, null, "ray-ban");
        var upper = await service.FilterAsync(null, null, null, "RAY-BAN");
        Assert.Equal(byBrand.Select(p => p.Id), lower.Select(p => p.Id));
        Assert.Equal(byBrand.Select(p => p.Id), upper.Select(p => p.Id));

        // e) Comodines LIKE literales (%, _, [)
        var literalWildcards = await service.FilterAsync(null, null, null, "100%_Especial[Pro]");
        Assert.Single(literalWildcards);
        Assert.Equal(p2.Id, literalWildcards[0].Id);

        var onlyPercent = await service.FilterAsync(null, null, null, "%");
        Assert.Single(onlyPercent);

        // f) Término vacío o espacios -> devuelve todo el catálogo activo
        var totalActive = await ctx.Products.CountAsync(p => p.Activo);
        var all = await service.FilterAsync(null, null, null, "   ");
        Assert.Equal(totalActive, all.Count);
    }
}
