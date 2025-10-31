using Microsoft.SemanticKernel;
using Microsoft.EntityFrameworkCore;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.Models;
using EcommerceAIChatbot.DTOs;

namespace EcommerceAIChatbot.Plugins;

public class OrderPlugin
{
    private readonly EcommerceDbContext _context;

    public OrderPlugin(EcommerceDbContext context)
    {
        _context = context;
    }

    [KernelFunction("GetAllOrders")]
    public async Task<string> GetAllOrders()
    {
        var orders = await _context.Orders
            .Include(o => o.OrderItems)
            .ThenInclude(oi => oi.Product)
            .Select(o => new OrderDto
            {
                Id = o.Id,
                CustomerName = o.CustomerName,
                OrderDate = o.OrderDate,
                TotalAmount = o.TotalAmount,
                Status = o.Status,
                OrderItems = o.OrderItems.Select(oi => new OrderItemDto
                {
                    Id = oi.Id,
                    ProductId = oi.ProductId,
                    ProductName = oi.Product.Name,
                    Quantity = oi.Quantity,
                    UnitPrice = oi.UnitPrice
                }).ToList()
            })
            .ToListAsync();

        return System.Text.Json.JsonSerializer.Serialize(orders);
    }

    [KernelFunction("GetOrderById")]
    public async Task<string> GetOrderById(int orderId)
    {
        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .ThenInclude(oi => oi.Product)
            .Where(o => o.Id == orderId)
            .Select(o => new OrderDto
            {
                Id = o.Id,
                CustomerName = o.CustomerName,
                OrderDate = o.OrderDate,
                TotalAmount = o.TotalAmount,
                Status = o.Status,
                OrderItems = o.OrderItems.Select(oi => new OrderItemDto
                {
                    Id = oi.Id,
                    ProductId = oi.ProductId,
                    ProductName = oi.Product.Name,
                    Quantity = oi.Quantity,
                    UnitPrice = oi.UnitPrice
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (order == null)
            return "Order not found";

        return System.Text.Json.JsonSerializer.Serialize(order);
    }

    [KernelFunction("CreateOrder")]
    public async Task<string> CreateOrder(string customerName, List<CreateOrderItemDto> orderItems)
    {
        try
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            // Create order
            var order = new Order
            {
                CustomerName = customerName,
                OrderDate = DateTime.UtcNow,
                Status = "Pending",
                TotalAmount = 0
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            decimal totalAmount = 0;

            // Create order items
            foreach (var item in orderItems)
            {
                var product = await _context.Products.FindAsync(item.ProductId);
                if (product == null)
                {
                    await transaction.RollbackAsync();
                    return $"Product with ID {item.ProductId} not found";
                }

                if (product.Stock < item.Quantity)
                {
                    await transaction.RollbackAsync();
                    return $"Insufficient stock for product '{product.Name}'. Available: {product.Stock}, Requested: {item.Quantity}";
                }

                var orderItem = new OrderItem
                {
                    OrderId = order.Id,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = product.Price
                };

                _context.OrderItems.Add(orderItem);
                totalAmount += orderItem.UnitPrice * orderItem.Quantity;

                // Update product stock
                product.Stock -= item.Quantity;
            }

            // Update order total
            order.TotalAmount = totalAmount;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return $"Order created successfully with ID {order.Id}. Total amount: ${totalAmount:F2}";
        }
        catch (Exception ex)
        {
            return $"Error creating order: {ex.Message}";
        }
    }

    [KernelFunction("UpdateOrderStatus")]
    public async Task<string> UpdateOrderStatus(int orderId, string status)
    {
        try
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null)
                return "Order not found";

            order.Status = status;
            await _context.SaveChangesAsync();

            return $"Order with ID {orderId} status updated to '{status}'";
        }
        catch (Exception ex)
        {
            return $"Error updating order status: {ex.Message}";
        }
    }

    [KernelFunction("GetOrdersByCustomer")]
    public async Task<string> GetOrdersByCustomer(string customerName)
    {
        var orders = await _context.Orders
            .Include(o => o.OrderItems)
            .ThenInclude(oi => oi.Product)
            .Where(o => o.CustomerName.ToLower().Contains(customerName.ToLower()))
            .Select(o => new OrderDto
            {
                Id = o.Id,
                CustomerName = o.CustomerName,
                OrderDate = o.OrderDate,
                TotalAmount = o.TotalAmount,
                Status = o.Status,
                OrderItems = o.OrderItems.Select(oi => new OrderItemDto
                {
                    Id = oi.Id,
                    ProductId = oi.ProductId,
                    ProductName = oi.Product.Name,
                    Quantity = oi.Quantity,
                    UnitPrice = oi.UnitPrice
                }).ToList()
            })
            .ToListAsync();

        return System.Text.Json.JsonSerializer.Serialize(orders);
    }

    [KernelFunction("CancelOrder")]
    public async Task<string> CancelOrder(int orderId)
    {
        try
        {
            using var transaction = await _context.Database.BeginTransactionAsync();

            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
                return "Order not found";

            if (order.Status == "Cancelled")
                return "Order is already cancelled";

            // Restore product stock
            foreach (var orderItem in order.OrderItems)
            {
                var product = orderItem.Product;
                product.Stock += orderItem.Quantity;
            }

            order.Status = "Cancelled";
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return $"Order with ID {orderId} cancelled successfully. Product stock restored.";
        }
        catch (Exception ex)
        {
            return $"Error cancelling order: {ex.Message}";
        }
    }
}
