using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FoodCampus;

// ==========================================
// 📁 BLOQUE: DOMINIO (01_va.md / Blindaje 12)
// ==========================================

public class Customer {
    [Key] public int Id { get; set; }
    public required string Nombre { get; set; }
    public required string Email { 
        get; 
        set => field = value.Contains('@') ? value : throw new ArgumentException("Email invalido"); 
    }
}

public class Restaurante {
    [Key] public int Id { get; set; }
    public required string Nombre { get; set; }
    public required string Especialidad { get; set; }
    public TimeOnly HorarioApertura { get; set; }
    public TimeOnly HorarioCierre { get; set; }
}

public class Product {
    [Key] public int Id { get; set; }
    public required string Nombre { get; set; }
    public int Stock { 
        get; 
        set => field = value >= 0 ? value : throw new ArgumentException("Stock no puede ser negativo"); 
    }
    public decimal Precio { 
        get; 
        set => field = value > 0 ? value : throw new ArgumentException("Precio debe ser mayor a 0"); 
    }
}

public class Pedido {
    [Key] public int IdPedido { get; set; }
    public int IdUsuario { get; set; }
    public DateTime FechaHora { get; set; }
    public decimal CostoEnvio { 
        get; 
        set => field = value >= 0 ? value : throw new ArgumentException("Costo no puede ser negativo"); 
    }
    public List<DetallePedido> Detalles { get; set; } = [];
}

public class DetallePedido {
    [Key] public int IdDetalle { get; set; }
    public int IdPedido { get; set; }
    public int IdProducto { get; set; }
    public required string NombreProducto { get; set; }
    public int Cantidad { 
        get; 
        set => field = value > 0 ? value : throw new ArgumentException("Cantidad debe ser mayor a 0"); 
    }
    public decimal Subtotal { get; set; }
}

// ==========================================
// 📁 BLOQUE: INFRAESTRUCTURA (03_ejercicio1.md)
// ==========================================

public class FoodDbContext(DbContextOptions<FoodDbContext> options) : DbContext(options) {
    public DbSet<Customer> Customers { get; set; } = null!;
    public DbSet<Restaurante> Restaurantes { get; set; } = null!;
    public DbSet<Product> Products { get; set; } = null!;
    public DbSet<Pedido> Pedidos { get; set; } = null!;
    public DbSet<DetallePedido> DetallesPedidos { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder) {
        modelBuilder.Entity<Pedido>().Property(p => p.CostoEnvio).HasPrecision(19, 4);
        modelBuilder.Entity<DetallePedido>().Property(p => p.Subtotal).HasPrecision(19, 4);
        modelBuilder.Entity<Product>().Property(p => p.Precio).HasPrecision(19, 4);
    }
}

// ==========================================
// 📁 BLOQUE: APLICACIÓN (02_maestro / 05_ejercicio3)
// ==========================================

public static class RestauranteExtensions {
    public static bool IsOpen(this Restaurante r) {
        var now = TimeOnly.FromDateTime(DateTime.Now);
        return now >= r.HorarioApertura && now <= r.HorarioCierre;
    }
}

public interface IFoodService {
    Task<List<Restaurante>> GetRestaurantesAsync();
    Task<List<Product>> GetProductsAsync();
    Task AddRestauranteAsync(Restaurante r);
    Task AddProductAsync(Product p);
    Task AddCustomerAsync(Customer c);
    Task<List<Customer>> GetCustomersAsync();
    Task<Pedido> CreateSaleAsync(int customerId, List<(int productId, int qty)> items);
    IAsyncEnumerable<Product> GetLowStockProducts(CancellationToken ct = default);
    Task<List<Pedido>> GetSalesByDateAsync(DateTime start, DateTime end);
}

public class FoodServiceImpl(FoodDbContext db) : IFoodService {
    public async Task<List<Restaurante>> GetRestaurantesAsync() => await db.Restaurantes.AsNoTracking().ToListAsync();
    public async Task<List<Product>> GetProductsAsync() => await db.Products.AsNoTracking().ToListAsync();
    public async Task AddRestauranteAsync(Restaurante r) { db.Restaurantes.Add(r); await db.SaveChangesAsync(); }
    public async Task AddProductAsync(Product p) { db.Products.Add(p); await db.SaveChangesAsync(); }
    public async Task AddCustomerAsync(Customer c) { db.Customers.Add(c); await db.SaveChangesAsync(); }
    public async Task<List<Customer>> GetCustomersAsync() => await db.Customers.AsNoTracking().ToListAsync();
    
    public async Task<Pedido> CreateSaleAsync(int customerId, List<(int productId, int qty)> items) {
        var pedido = new Pedido { IdUsuario = customerId, FechaHora = DateTime.Now, CostoEnvio = 15.0m };
        foreach (var item in items) {
            var prod = await db.Products.FindAsync(item.productId) ?? throw new Exception("Producto no existe");
            if (prod.Stock < item.qty) throw new Exception($"Stock insuficiente para {prod.Nombre}");
            
            prod.Stock -= item.qty;
            pedido.Detalles.Add(new DetallePedido { 
                IdProducto = prod.Id, NombreProducto = prod.Nombre, 
                Cantidad = item.qty, Subtotal = prod.Precio * item.qty 
            });
        }
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();
        return pedido;
    }

    public async IAsyncEnumerable<Product> GetLowStockProducts([EnumeratorCancellation] CancellationToken ct = default) {
        var query = db.Products.AsNoTracking().Where(p => p.Stock < 50).AsAsyncEnumerable();
        await foreach (var p in query.WithCancellation(ct)) yield return p;
    }

    public async Task<List<Pedido>> GetSalesByDateAsync(DateTime start, DateTime end) => 
        await db.Pedidos.AsNoTracking().Include(p => p.Detalles)
            .Where(p => p.FechaHora >= start && p.FechaHora <= end).ToListAsync();
}

// ==========================================
// 📁 BLOQUE: API / CONSOLA (UX PREMIUM)
// ==========================================

public class Program {
    public static async Task Main(string[] args) {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddDbContext<FoodDbContext>(opt => opt.UseInMemoryDatabase("FoodCampusDB"));
        builder.Services.AddScoped<IFoodService, FoodServiceImpl>();

        using var host = builder.Build();
        await SeedData(host);

        bool exit = false;
        while (!exit) {
            Console.Clear();
            DrawHeader("SISTEMA INTEGRAL FOODCAMPUS - UTM");
            Console.WriteLine(" 1. Ver Restaurantes         5. Registrar Cliente     9. Generar Venta");
            Console.WriteLine(" 2. Ver Inventario           6. Registrar Restaurante");
            Console.WriteLine(" 3. Alerta Stock Bajo        7. Registrar Producto");
            Console.WriteLine(" 4. Ver Clientes             8. Reporte de Ventas     0. Salir");
            Console.Write("\n Seleccione una opción: ");

            if (!int.TryParse(Console.ReadLine(), out int option)) continue;

            using var scope = host.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IFoodService>();

            try {
                switch (option) {
                    case 1: await ListRestaurantes(service); break;
                    case 2: await ListProducts(service); break;
                    case 3: await ShowLowStock(service); break;
                    case 4: await ListCustomers(service); break;
                    case 5: await RegisterCustomer(service); break;
                    case 6: await RegisterRestaurante(service); break;
                    case 7: await RegisterProduct(service); break;
                    case 8: await ShowSalesReport(service); break;
                    case 9: await CreateSaleFlow(service); break;
                    case 0: exit = true; break;
                }
            } catch (Exception ex) {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\n (!) ERROR: {ex.Message}");
                Console.ResetColor();
            }

            if (!exit) { Console.WriteLine("\n Presione una tecla..."); Console.ReadKey(); }
        }
    }

    private static async Task SeedData(IHost host) {
        using var scope = host.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IFoodService>();
        if (!(await service.GetRestaurantesAsync()).Any()) {
            await service.AddRestauranteAsync(new Restaurante { Nombre = "Comedor Central", Especialidad = "UTM", HorarioApertura = new TimeOnly(8,0), HorarioCierre = new TimeOnly(18,0) });
            await service.AddProductAsync(new Product { Nombre = "Tacos al Pastor", Stock = 30, Precio = 45.0m });
            await service.AddCustomerAsync(new Customer { Nombre = "Admin UTM", Email = "admin@utm.mx" });
        }
    }

    private static void DrawHeader(string title) {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("╔" + new string('═', 65) + "╗");
        Console.WriteLine($"║ {title,-63} ║");
        Console.WriteLine("╚" + new string('═', 65) + "╝");
        Console.ResetColor();
    }

    private static async Task ListRestaurantes(IFoodService s) {
        var list = await s.GetRestaurantesAsync();
        Console.WriteLine("\n╔" + new string('═', 65) + "╗");
        Console.WriteLine($"║ {"RESTAURANTE",-30} | {"ESTADO",-10} | {"HORARIO",-15} ║");
        Console.WriteLine("╟" + new string('─', 65) + "╢");
        foreach (var r in list) {
            Console.Write("║ "); Console.Write($"{r.Nombre,-30} | ");
            Console.ForegroundColor = r.IsOpen() ? ConsoleColor.Green : ConsoleColor.Red;
            Console.Write($"{(r.IsOpen()?"ABIERTO":"CERRADO"),-10}"); Console.ResetColor();
            Console.WriteLine($" | {r.HorarioApertura}-{r.HorarioCierre,-10} ║");
        }
        Console.WriteLine("╚" + new string('═', 65) + "╝");
    }

    private static async Task ListProducts(IFoodService s) {
        var list = await s.GetProductsAsync();
        Console.WriteLine("\n╔" + new string('═', 65) + "╗");
        Console.WriteLine($"║ {"ID",-4} | {"PRODUCTO",-30} | {"STOCK",-8} | {"PRECIO",-10} ║");
        Console.WriteLine("╟" + new string('─', 65) + "╢");
        foreach (var p in list) Console.WriteLine($"║ {p.Id,-4} | {p.Nombre,-30} | {p.Stock,-8} | ${p.Precio,-9:F2} ║");
        Console.WriteLine("╚" + new string('═', 65) + "╝");
    }

    private static async Task RegisterRestaurante(IFoodService s) {
        Console.Write(" Nombre: "); string n = Console.ReadLine()!;
        Console.Write(" Especialidad: "); string e = Console.ReadLine()!;
        Console.Write(" Apertura (HH:mm): "); var ha = TimeOnly.Parse(Console.ReadLine()!);
        Console.Write(" Cierre (HH:mm): "); var hc = TimeOnly.Parse(Console.ReadLine()!);
        await s.AddRestauranteAsync(new Restaurante { Nombre = n, Especialidad = e, HorarioApertura = ha, HorarioCierre = hc });
        Console.WriteLine(" [OK] Restaurante guardado.");
    }

    private static async Task RegisterProduct(IFoodService s) {
        Console.Write(" Nombre: "); string n = Console.ReadLine()!;
        Console.Write(" Stock Inicial: "); int st = int.Parse(Console.ReadLine()!);
        Console.Write(" Precio: "); decimal pr = decimal.Parse(Console.ReadLine()!);
        await s.AddProductAsync(new Product { Nombre = n, Stock = st, Precio = pr });
        Console.WriteLine(" [OK] Producto guardado.");
    }

    private static async Task ListCustomers(IFoodService s) {
        var list = await s.GetCustomersAsync();
        Console.WriteLine("\n--- LISTADO DE CLIENTES ---");
        foreach (var c in list) Console.WriteLine($" {c.Id} | {c.Nombre,-20} | {c.Email}");
    }

    private static async Task RegisterCustomer(IFoodService s) {
        Console.Write(" Nombre: "); string n = Console.ReadLine()!;
        Console.Write(" Email: "); string e = Console.ReadLine()!;
        await s.AddCustomerAsync(new Customer { Nombre = n, Email = e });
        Console.WriteLine(" [OK] Cliente registrado.");
    }

    private static async Task CreateSaleFlow(IFoodService s) {
        Console.Write(" ID Cliente: "); int cid = int.Parse(Console.ReadLine()!);
        var items = new List<(int, int)>();
        while(true) {
            Console.Write(" ID Producto (0 para finalizar): "); int pid = int.Parse(Console.ReadLine()!);
            if(pid == 0) break;
            Console.Write(" Cantidad: "); int qty = int.Parse(Console.ReadLine()!);
            items.Add((pid, qty));
        }
        var p = await s.CreateSaleAsync(cid, items);
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"\n [TICKET] Venta #{p.IdPedido} generada con éxito.");
        Console.ResetColor();
    }

    private static async Task ShowLowStock(IFoodService s) {
        Console.WriteLine("\n--- ALERTAS DE STOCK CRÍTICO ---");
        await foreach(var p in s.GetLowStockProducts()) Console.WriteLine($" [!] {p.Nombre,-20} | Stock: {p.Stock}");
    }

    private static async Task ShowSalesReport(IFoodService s) {
        Console.Write(" Inicio (yyyy-mm-dd): "); DateTime st = DateTime.Parse(Console.ReadLine()!);
        Console.Write(" Fin (yyyy-mm-dd): "); DateTime en = DateTime.Parse(Console.ReadLine()!);
        var sales = await s.GetSalesByDateAsync(st, en);
        foreach(var v in sales) Console.WriteLine($" Pedido #{v.IdPedido} | Total Items: {v.Detalles.Count} | Envío: ${v.CostoEnvio:F2}");
    }
}
