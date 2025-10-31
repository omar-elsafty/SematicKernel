using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EcommerceAIChatbot.Data;
using EcommerceAIChatbot.DTOs;

namespace EcommerceAIChatbot.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/orders")
            .WithTags("Orders")
            .WithOpenApi();

        group.MapGet("/", async (EcommerceDbContext context) =>
        {
            var orders = await context.Orders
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

            return Results.Ok(orders);
        })
        .WithName("GetAllOrders")
        .WithSummary("Get all orders")
        .WithDescription("Retrieves a list of all orders with their order items");

        group.MapGet("/{id:int}", async (int id, EcommerceDbContext context) =>
        {
            var order = await context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .Where(o => o.Id == id)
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
                return Results.NotFound();

            return Results.Ok(order);
        })
        .WithName("GetOrderById")
        .WithSummary("Get order by ID")
        .WithDescription("Retrieves a specific order by its ID");

        group.MapGet("/customer/{customerName}", async (string customerName, EcommerceDbContext context) =>
        {
            var orders = await context.Orders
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

            return Results.Ok(orders);
        })
        .WithName("GetOrdersByCustomer")
        .WithSummary("Get orders by customer name")
        .WithDescription("Retrieves all orders for a specific customer");

        group.MapPost("/", async ([FromBody] CreateOrderDto dto, EcommerceDbContext context) =>
        {
            using var transaction = await context.Database.BeginTransactionAsync();

            try
            {
                // Create order
                var order = new Models.Order
                {
                    CustomerName = dto.CustomerName,
                    OrderDate = DateTime.UtcNow,
                    Status = "Pending",
                    TotalAmount = 0
                };

                context.Orders.Add(order);
                await context.SaveChangesAsync();

                decimal totalAmount = 0;

                // Create order items
                foreach (var item in dto.OrderItems)
                {
                    var product = await context.Products.FindAsync(item.ProductId);
                    if (product == null)
                    {
                        await transaction.RollbackAsync();
                        return Results.BadRequest($"Product with ID {item.ProductId} not found");
                    }

                    if (product.Stock < item.Quantity)
                    {
                        await transaction.RollbackAsync();
                        return Results.BadRequest($"Insufficient stock for product '{product.Name}'. Available: {product.Stock}, Requested: {item.Quantity}");
                    }

                    var orderItem = new Models.OrderItem
                    {
                        OrderId = order.Id,
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        UnitPrice = product.Price
                    };

                    context.OrderItems.Add(orderItem);
                    totalAmount += orderItem.UnitPrice * orderItem.Quantity;

                    // Update product stock
                    product.Stock -= item.Quantity;
                }

                // Update order total
                order.TotalAmount = totalAmount;
                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                var result = new OrderDto
                {
                    Id = order.Id,
                    CustomerName = order.CustomerName,
                    OrderDate = order.OrderDate,
                    TotalAmount = order.TotalAmount,
                    Status = order.Status,
                    OrderItems = dto.OrderItems.Select(oi => new OrderItemDto
                    {
                        ProductId = oi.ProductId,
                        Quantity = oi.Quantity,
                        UnitPrice = 0 // Will be populated from actual order items
                    }).ToList()
                };

                return Results.Created($"/api/orders/{order.Id}", result);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return Results.Problem($"Error creating order: {ex.Message}");
            }
        })
        .WithName("CreateOrder")
        .WithSummary("Create a new order")
        .WithDescription("Creates a new order with order items and updates product stock");

        group.MapPut("/{id:int}/status", async (int id, [FromBody] string status, EcommerceDbContext context) =>
        {
            var order = await context.Orders.FindAsync(id);
            if (order == null)
                return Results.NotFound();

            order.Status = status;
            await context.SaveChangesAsync();

            return Results.Ok(new { message = $"Order status updated to '{status}'" });
        })
        .WithName("UpdateOrderStatus")
        .WithSummary("Update order status")
        .WithDescription("Updates the status of an existing order");

        group.MapPut("/{id:int}/cancel", async (int id, EcommerceDbContext context) =>
        {
            using var transaction = await context.Database.BeginTransactionAsync();

            try
            {
                var order = await context.Orders
                    .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                    return Results.NotFound();

                if (order.Status == "Cancelled")
                    return Results.BadRequest("Order is already cancelled");

                // Restore product stock
                foreach (var orderItem in order.OrderItems)
                {
                    var product = orderItem.Product;
                    product.Stock += orderItem.Quantity;
                }

                order.Status = "Cancelled";
                await context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Results.Ok(new { message = "Order cancelled successfully. Product stock restored." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return Results.Problem($"Error cancelling order: {ex.Message}");
            }
        })
        .WithName("CancelOrder")
        .WithSummary("Cancel an order")
        .WithDescription("Cancels an order and restores product stock");
    }
}
