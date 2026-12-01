using Microsoft.EntityFrameworkCore;
using LentSoft.Web.Data;
using LentSoft.Web.Models.Entities;

namespace LentSoft.Web.Services;

public class CartService : ICartService
{
    private readonly LentSoftDbContext _context;

    public CartService(LentSoftDbContext context)
    {
        _context = context;
    }

    private async Task<Cart> GetOrCreateCartAsync(int userId)
    {
        var cart = await _context.Carts
            .Include(c => c.CartItems)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart == null)
        {
            cart = new Cart
            {
                UserId = userId,
                FechaCreacion = DateTime.UtcNow
            };
            _context.Carts.Add(cart);
            await _context.SaveChangesAsync();
        }

        return cart;
    }

    public async Task<CartItem> AddToCartAsync(int userId, int productId, int cantidad)
    {
        if (cantidad <= 0)
        {
            throw new ArgumentException("La cantidad debe ser mayor a cero.", nameof(cantidad));
        }

        var cart = await GetOrCreateCartAsync(userId);
        var product = await _context.Products.FindAsync(productId);
        if (product == null || !product.Activo)
        {
            throw new ArgumentException("Producto no encontrado o no disponible.");
        }

        var price = product.PrecioDescuento.HasValue && product.PrecioDescuento < product.Precio
            ? product.PrecioDescuento.Value
            : product.Precio;

        var cartItem = cart.CartItems.FirstOrDefault(ci => ci.ProductId == productId);
        var nuevaCantidad = (cartItem?.Cantidad ?? 0) + cantidad;

        if (product.Stock <= 0)
        {
            throw new InvalidOperationException($"Lo sentimos, «{product.Nombre}» no tiene stock disponible.");
        }

        if (nuevaCantidad > product.Stock)
        {
            throw new InvalidOperationException($"Solo hay {product.Stock} unidad(es) disponible(s) de «{product.Nombre}».");
        }

        if (cartItem != null)
        {
            cartItem.Cantidad = nuevaCantidad;
            cartItem.PrecioUnitario = price; // Update to latest price
        }
        else
        {
            cartItem = new CartItem
            {
                CartId = cart.Id,
                ProductId = productId,
                Cantidad = cantidad,
                PrecioUnitario = price
            };
            _context.CartItems.Add(cartItem);
        }

        await _context.SaveChangesAsync();
        return cartItem;
    }

    public async Task<Cart?> GetCartAsync(int userId)
    {
        return await _context.Carts
            .Include(c => c.CartItems)
                .ThenInclude(ci => ci.Product)
            .FirstOrDefaultAsync(c => c.UserId == userId);
    }

    public async Task<CartItem?> UpdateQuantityAsync(int userId, int productId, int cantidad)
    {
        var cart = await _context.Carts
            .FirstOrDefaultAsync(c => c.UserId == userId);
        if (cart == null) return null;

        var cartItem = await _context.CartItems
            .FirstOrDefaultAsync(ci => ci.CartId == cart.Id && ci.ProductId == productId);

        if (cartItem == null) return null;

        if (cantidad <= 0)
        {
            _context.CartItems.Remove(cartItem);
            cartItem = null;
        }
        else
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null || !product.Activo || product.Stock <= 0)
            {
                throw new InvalidOperationException("Este producto ya no tiene stock disponible.");
            }
            if (cantidad > product.Stock)
            {
                throw new InvalidOperationException($"Solo hay {product.Stock} unidad(es) disponible(s) de «{product.Nombre}».");
            }
            cartItem.Cantidad = cantidad;
        }

        await _context.SaveChangesAsync();
        return cartItem;
    }

    public async Task<bool> RemoveItemAsync(int userId, int productId)
    {
        var cart = await _context.Carts
            .FirstOrDefaultAsync(c => c.UserId == userId);
        if (cart == null) return false;

        var cartItem = await _context.CartItems
            .FirstOrDefaultAsync(ci => ci.CartId == cart.Id && ci.ProductId == productId);

        if (cartItem == null) return false;

        _context.CartItems.Remove(cartItem);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ClearCartAsync(int userId)
    {
        var cart = await _context.Carts
            .Include(c => c.CartItems)
            .FirstOrDefaultAsync(c => c.UserId == userId);
        if (cart == null) return false;

        _context.CartItems.RemoveRange(cart.CartItems);
        await _context.SaveChangesAsync();
        return true;
    }
}
