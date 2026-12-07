using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using CafeManagement.Api.Data;
using CafeManagement.Api.Services.Authentication;
using CafeManagement.Core.Models;

namespace CafeManagement.Tests;

public sealed class TestDbContextScope : IDisposable
{
    public SqliteConnection Connection { get; }
    public CafeDbContext Db { get; }

    public TestDbContextScope()
    {
        Connection = new SqliteConnection("DataSource=:memory:");
        Connection.Open();

        var options = new DbContextOptionsBuilder<CafeDbContext>()
            .UseSqlite(Connection)
            .Options;

        Db = new CafeDbContext(options);
        Db.Database.EnsureCreated();
    }

    public async Task<SeedFixture> SeedBasicAsync()
    {
        var br1 = new Branch
        {
            BranchCode = "BR01",
            BranchName = "Chi nhánh Quận 1",
            Address = "123 Lê Lợi, Q1",
            Phone = "02838111111",
            IsActive = true
        };
        var br2 = new Branch
        {
            BranchCode = "BR02",
            BranchName = "Chi nhánh Bình Thạnh",
            Address = "475A Điện Biên Phủ",
            Phone = "02838222222",
            IsActive = true
        };
        Db.Branches.AddRange(br1, br2);
        await Db.SaveChangesAsync();

        var roleCashier = new Role { RoleCode = "CASHIER", RoleName = "Thu ngân" };
        var roleOwner = new Role { RoleCode = "OWNER", RoleName = "Chủ chuỗi" };
        Db.Roles.AddRange(roleCashier, roleOwner);
        await Db.SaveChangesAsync();

        var empCashier = new Employee { EmployeeCode = "EMP_CASH", FullName = "Trần Thu Ngân", Phone = "0909000111", Status = "ACTIVE" };
        var empLocked = new Employee { EmployeeCode = "EMP_LOCK", FullName = "Nhân Viên Khóa", Phone = "0909000222", Status = "ACTIVE" };
        Db.Employees.AddRange(empCashier, empLocked);
        await Db.SaveChangesAsync();

        var accCashier = new UserAccount
        {
            EmployeeId = empCashier.EmployeeId,
            Username = "cashier_test",
            PasswordHash = AuthenticationService.HashMd5("pass123"),
            PasswordSalt = "SALT",
            IsActive = true,
            IsLocked = false
        };
        var accLocked = new UserAccount
        {
            EmployeeId = empLocked.EmployeeId,
            Username = "locked_test",
            PasswordHash = AuthenticationService.HashMd5("pass123"),
            PasswordSalt = "SALT",
            IsActive = false,
            IsLocked = true
        };
        Db.UserAccounts.AddRange(accCashier, accLocked);
        await Db.SaveChangesAsync();

        Db.UserRoleBranchAssignments.Add(new UserRoleBranchAssignment
        {
            UserId = accCashier.UserId,
            RoleId = roleCashier.RoleId,
            BranchId = br1.BranchId,
            IsActive = true
        });
        await Db.SaveChangesAsync();

        var cat = new ProductCategory { CategoryCode = "CAPHE", CategoryName = "Cà phê", DisplayOrder = 1, IsActive = true };
        Db.ProductCategories.Add(cat);
        await Db.SaveChangesAsync();

        var product = new Product
        {
            CategoryId = cat.CategoryId,
            ProductCode = "CF_SUA_DA",
            ProductName = "Cà phê sữa đá",
            BasePrice = 35000m,
            IsActive = true
        };
        Db.Products.Add(product);
        await Db.SaveChangesAsync();

        var variantM = new ProductVariant { ProductId = product.ProductId, SkuCode = "CF_SUA_DA_M", Size = "M", ExtraPrice = 0m, IsActive = true };
        var variantL = new ProductVariant { ProductId = product.ProductId, SkuCode = "CF_SUA_DA_L", Size = "L", ExtraPrice = 10000m, IsActive = true };
        Db.ProductVariants.AddRange(variantM, variantL);
        await Db.SaveChangesAsync();

        var ingCoffee = new Ingredient { IngredientCode = "ING_ROBUSTA", IngredientName = "Cà phê Robusta", BaseUom = "g", MinStockAlert = 200m, IsActive = true };
        var ingMilk = new Ingredient { IngredientCode = "ING_SUADAC", IngredientName = "Sữa đặc", BaseUom = "ml", MinStockAlert = 200m, IsActive = true };
        var ingPearl = new Ingredient { IngredientCode = "ING_TRANCHAU", IngredientName = "Trân châu đen", BaseUom = "g", MinStockAlert = 100m, IsActive = true };
        Db.Ingredients.AddRange(ingCoffee, ingMilk, ingPearl);
        await Db.SaveChangesAsync();

        Db.BranchInventories.AddRange(
            new BranchInventory { BranchId = br1.BranchId, IngredientId = ingCoffee.IngredientId, QuantityOnHand = 1000m },
            new BranchInventory { BranchId = br1.BranchId, IngredientId = ingMilk.IngredientId, QuantityOnHand = 1000m },
            new BranchInventory { BranchId = br1.BranchId, IngredientId = ingPearl.IngredientId, QuantityOnHand = 500m },
            new BranchInventory { BranchId = br2.BranchId, IngredientId = ingCoffee.IngredientId, QuantityOnHand = 100m },
            new BranchInventory { BranchId = br2.BranchId, IngredientId = ingMilk.IngredientId, QuantityOnHand = 100m },
            new BranchInventory { BranchId = br2.BranchId, IngredientId = ingPearl.IngredientId, QuantityOnHand = 100m }
        );
        await Db.SaveChangesAsync();

        var recipe = new Recipe { VariantId = variantM.VariantId, Description = "Công thức chuẩn Size M" };
        Db.Recipes.Add(recipe);
        await Db.SaveChangesAsync();

        var rv = new RecipeVersion { RecipeId = recipe.RecipeId, VersionNumber = 1, IsCurrent = true };
        Db.RecipeVersions.Add(rv);
        await Db.SaveChangesAsync();

        Db.RecipeDetails.AddRange(
            new RecipeDetail { RecipeVersionId = rv.RecipeVersionId, IngredientId = ingCoffee.IngredientId, Quantity = 25m, Uom = "g" },
            new RecipeDetail { RecipeVersionId = rv.RecipeVersionId, IngredientId = ingMilk.IngredientId, Quantity = 40m, Uom = "ml" }
        );
        await Db.SaveChangesAsync();

        var topping = new Topping { ToppingCode = "TOP_TC", ToppingName = "Trân châu đen", Price = 8000m, IsActive = true };
        Db.Toppings.Add(topping);
        await Db.SaveChangesAsync();

        Db.ToppingRecipeDetails.Add(new ToppingRecipeDetail
        {
            ToppingId = topping.ToppingId,
            IngredientId = ingPearl.IngredientId,
            Quantity = 30m,
            Uom = "g"
        });
        await Db.SaveChangesAsync();

        var customer = new Customer
        {
            PhoneNumber = "0909888777",
            FullName = "Nguyễn Khách Hàng",
            MembershipTier = "BRONZE",
            TotalPoints = 50,
            LifetimePoints = 50,
            TotalSpent = 500000m,
            IsActive = true
        };
        Db.Customers.Add(customer);
        await Db.SaveChangesAsync();

        var supplier = new Supplier
        {
            SupplierCode = "NCC_TEST",
            SupplierName = "Nhà cung cấp Test",
            Phone = "0901234567",
            IsActive = true
        };
        Db.Suppliers.Add(supplier);
        await Db.SaveChangesAsync();

        return new SeedFixture
        {
            Branch1 = br1,
            Branch2 = br2,
            CashierUser = accCashier,
            LockedUser = accLocked,
            Product = product,
            VariantM = variantM,
            VariantL = variantL,
            IngCoffee = ingCoffee,
            IngMilk = ingMilk,
            IngPearl = ingPearl,
            Topping = topping,
            Customer = customer,
            Supplier = supplier
        };
    }

    public void Dispose()
    {
        Db.Dispose();
        Connection.Dispose();
    }
}

public sealed class SeedFixture
{
    public required Branch Branch1 { get; init; }
    public required Branch Branch2 { get; init; }
    public required UserAccount CashierUser { get; init; }
    public required UserAccount LockedUser { get; init; }
    public required Product Product { get; init; }
    public required ProductVariant VariantM { get; init; }
    public required ProductVariant VariantL { get; init; }
    public required Ingredient IngCoffee { get; init; }
    public required Ingredient IngMilk { get; init; }
    public required Ingredient IngPearl { get; init; }
    public required Topping Topping { get; init; }
    public required Customer Customer { get; init; }
    public required Supplier Supplier { get; init; }
}
