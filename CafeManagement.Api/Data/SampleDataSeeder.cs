using Microsoft.EntityFrameworkCore;
using CafeManagement.Api.Services.Authentication;
using CafeManagement.Api.Services.Customers;
using CafeManagement.Core.Models;

namespace CafeManagement.Api.Data;

public static class SampleDataSeeder
{
    public static async Task SeedAsync(CafeDbContext db, bool resetExisting)
    {
        Console.WriteLine("============================================================");
        Console.WriteLine("  CAFE MANAGEMENT — BỘ KHỞI TẠO DỮ LIỆU MẪU KIỂM THỬ (SEED) ");
        Console.WriteLine("============================================================");

        // 1. Đảm bảo các bảng mở rộng tồn tại
        await EnsureExtendedTablesAsync(db);

        if (!resetExisting && await db.Orders.CountAsync() >= 200)
        {
            Console.WriteLine("[SEED] CSDL đã có dữ liệu mẫu (>= 200 đơn hàng). Bỏ qua nạp mới.");
            Console.WriteLine("[SEED] Dùng tham số '--reset-seed' nếu muốn xóa sạch và nạp lại bộ dữ liệu chuẩn.");
            return;
        }

        if (resetExisting)
        {
            Console.WriteLine("[SEED] Đang dọn sạch dữ liệu cũ và reset IDENTITY...");
            await ClearAllDataAsync(db);
        }

        var rng = new Random(2026);
        var nowUtc = DateTime.UtcNow;
        var localNow = nowUtc.AddHours(7);
        var localToday = localNow.Date;

        // ============================================================
        // PHÂN HỆ 1: CHI NHÁNH, VAI TRÒ & NHÂN SỰ (5 BẢNG)
        // ============================================================
        Console.WriteLine("[1/7] Nạp Chi nhánh, Vai trò & Nhân sự...");

        var branches = new List<Branch>
        {
            new() { BranchCode = "BR01", BranchName = "Chi nhánh Quận 1 (Flagship)", Address = "123 Lê Lợi, P. Bến Thành, Q.1, TP.HCM", Phone = "02838111111", IsActive = true, CreatedAt = nowUtc.AddDays(-180) },
            new() { BranchCode = "BR02", BranchName = "Chi nhánh Bình Thạnh", Address = "475A Điện Biên Phủ, P.25, Q. Bình Thạnh, TP.HCM", Phone = "02838222222", IsActive = true, CreatedAt = nowUtc.AddDays(-150) },
            new() { BranchCode = "BR03", BranchName = "Chi nhánh Thủ Đức", Address = "280 Võ Văn Ngân, P. Bình Thọ, TP. Thủ Đức, TP.HCM", Phone = "02838333333", IsActive = true, CreatedAt = nowUtc.AddDays(-90) },
            new() { BranchCode = "BR04", BranchName = "Chi nhánh Phú Nhuận (Tạm ngưng)", Address = "88 Phan Xích Long, P.2, Q. Phú Nhuận, TP.HCM", Phone = "02838444444", IsActive = false, CreatedAt = nowUtc.AddDays(-200) }
        };
        db.Branches.AddRange(branches);
        await db.SaveChangesAsync();

        var br1 = branches[0];
        var br2 = branches[1];
        var br3 = branches[2];
        var br4 = branches[3];
        var activeBranches = new[] { br1, br2, br3 };

        var roles = new List<Role>
        {
            new() { RoleCode = "OWNER", RoleName = "Chủ chuỗi / Admin", Description = "Toàn quyền quản trị toàn bộ hệ thống và các chi nhánh" },
            new() { RoleCode = "BRANCH_MANAGER", RoleName = "Quản lý chi nhánh", Description = "Quản lý vận hành, báo cáo, kho và nhân sự tại chi nhánh" },
            new() { RoleCode = "CASHIER", RoleName = "Thu ngân", Description = "Bán hàng POS, mở/kết ca và thu ngân" },
            new() { RoleCode = "BARISTA", RoleName = "Pha chế", Description = "Theo dõi màn hình KDS và pha chế đồ uống" },
            new() { RoleCode = "INVENTORY_STAFF", RoleName = "Nhân viên kho", Description = "Quản lý tồn kho, kiểm kê, điều chuyển và tiếp nhận QC" }
        };
        db.Roles.AddRange(roles);
        await db.SaveChangesAsync();
        var roleByCode = roles.ToDictionary(r => r.RoleCode);

        string defaultPwdHash = AuthenticationService.HashMd5("123456");

        var staffSpecs = new (string Code, string FullName, string Phone, string Email, string Cccd, string Username, string RoleCode, Branch Branch, bool Active)[]
        {
            ("EMP_ADMIN",   "Nguyễn Văn Admin",   "0909000001", "admin@cafechain.vn",    "079090000001", "admin",        "OWNER",           br1, true),
            ("EMP_MGR01",   "Hoàng Minh Quân",    "0909000002", "quan.hm@cafechain.vn",  "079092000002", "manager1",     "BRANCH_MANAGER",  br1, true),
            ("EMP_CSH01",   "Trần Thị Thu Ngân",  "0909000003", "ngan.tt@cafechain.vn",  "079198000003", "cashier1",     "CASHIER",         br1, true),
            ("EMP_CSH01B",  "Võ Ngọc Hân",        "0909000004", "han.vn@cafechain.vn",   "079199000004", "cashier1b",    "CASHIER",         br1, true),
            ("EMP_BAR01",   "Lê Quốc Bảo",        "0909000005", "bao.lq@cafechain.vn",   "079200000005", "barista1",     "BARISTA",         br1, true),
            ("EMP_INV01",   "Phạm Thanh Tùng",    "0909000006", "tung.pt@cafechain.vn",  "079095000006", "kho1",         "INVENTORY_STAFF", br1, true),
            ("EMP_MGR02",   "Đặng Thu Thảo",      "0909000007", "thao.dt@cafechain.vn",  "079194000007", "manager2",     "BRANCH_MANAGER",  br2, true),
            ("EMP_CSH02",   "Nguyễn Hoài Nam",    "0909000008", "nam.nh@cafechain.vn",   "079201000008", "cashier2",     "CASHIER",         br2, true),
            ("EMP_BAR02",   "Bùi Gia Huy",        "0909000009", "huy.bg@cafechain.vn",   "079202000009", "barista2",     "BARISTA",         br2, true),
            ("EMP_INV02",   "Trịnh Văn Khoa",     "0909000010", "khoa.tv@cafechain.vn",  "079097000010", "kho2",         "INVENTORY_STAFF", br2, true),
            ("EMP_MGR03",   "Phan Anh Tuấn",      "0909000011", "tuan.pa@cafechain.vn",  "079093000011", "manager3",     "BRANCH_MANAGER",  br3, true),
            ("EMP_CSH03",   "Đỗ Mỹ Linh",         "0909000012", "linh.dm@cafechain.vn",  "079201000012", "cashier3",     "CASHIER",         br3, true),
            ("EMP_BAR03",   "Ngô Tấn Phát",       "0909000013", "phat.nt@cafechain.vn",  "079202000013", "barista3",     "BARISTA",         br3, true),
            ("EMP_LOCKED",  "Lý Tạm Khóa",        "0909000014", "locked@cafechain.vn",   "079199000014", "staff_locked", "CASHIER",         br1, false)
        };

        var userByUsername = new Dictionary<string, UserAccount>();
        for (int i = 0; i < staffSpecs.Length; i++)
        {
            var s = staffSpecs[i];
            var emp = new Employee
            {
                EmployeeCode = s.Code,
                FullName = s.FullName,
                Phone = s.Phone,
                Email = s.Email,
                CitizenId = s.Cccd,
                Status = s.Active ? "ACTIVE" : "INACTIVE",
                HireDate = nowUtc.Date.AddDays(-160 + i * 7)
            };
            db.Employees.Add(emp);
            await db.SaveChangesAsync();

            var user = new UserAccount
            {
                EmployeeId = emp.EmployeeId,
                Username = s.Username,
                PasswordHash = defaultPwdHash,
                PasswordSalt = "SALT_CAFE_2026",
                IsActive = s.Active,
                IsLocked = !s.Active,
                LastLoginAt = s.Active ? nowUtc.AddHours(-rng.Next(1, 24)) : nowUtc.AddDays(-20)
            };
            db.UserAccounts.Add(user);
            await db.SaveChangesAsync();

            user.Employee = emp;
            userByUsername[s.Username] = user;

            db.UserRoleBranchAssignments.Add(new UserRoleBranchAssignment
            {
                UserId = user.UserId,
                RoleId = roleByCode[s.RoleCode].RoleId,
                BranchId = s.Branch.BranchId,
                IsActive = s.Active,
                AssignedAt = emp.HireDate
            });
        }
        await db.SaveChangesAsync();

        // ============================================================
        // PHÂN HỆ 2 & 3: NGUYÊN LIỆU, DANH MỤC, SẢN PHẨM, TOPPING, BOM
        // ============================================================
        Console.WriteLine("[2/7] Nạp Nguyên vật liệu, Thực đơn, Biến thể, Topping & Công thức BOM...");

        var ingredients = new List<Ingredient>
        {
            new() { IngredientCode = "ING_ROBUSTA",        IngredientName = "Hạt Cà Phê Robusta Rang Mộc",     BaseUom = "g",   MinStockAlert = 1500, Description = "Robusta Buôn Ma Thuột rang vừa" },
            new() { IngredientCode = "ING_ARABICA",        IngredientName = "Hạt Cà Phê Arabica Cầu Đất",      BaseUom = "g",   MinStockAlert = 1200, Description = "Arabica pha Espresso & Latte" },
            new() { IngredientCode = "ING_SUADAC",         IngredientName = "Sữa Đặc Có Đường Ông Thọ",        BaseUom = "ml",  MinStockAlert = 2000, Description = "Sữa đặc pha cà phê truyền thống" },
            new() { IngredientCode = "ING_SUATUOI",        IngredientName = "Sữa Tươi Thanh Trùng Dalat",      BaseUom = "ml",  MinStockAlert = 4000, Description = "Sữa tươi không đường thanh trùng" },
            new() { IngredientCode = "ING_DA_VIEN",        IngredientName = "Đá Viên Tinh Khiết",              BaseUom = "g",   MinStockAlert = 10000, Description = "Đá viên tinh khiết pha chế" },
            new() { IngredientCode = "ING_TRA_DEN",        IngredientName = "Trà Đen Bảo Lộc Cao Cấp",         BaseUom = "ml",  MinStockAlert = 3000, Description = "Cốt trà đen ủ lạnh pha trà trái cây" },
            new() { IngredientCode = "ING_TRA_OOLONG",     IngredientName = "Trà Oolong Rang Nhẹ",             BaseUom = "ml",  MinStockAlert = 3000, Description = "Cốt trà Oolong pha trà sữa & trà sen" },
            new() { IngredientCode = "ING_DAO_MIENG",      IngredientName = "Đào Ngâm Miếng Rhodes",           BaseUom = "g",   MinStockAlert = 1000, Description = "Đào vàng ngâm đóng hộp" },
            new() { IngredientCode = "ING_TRANCHAU",       IngredientName = "Trân Châu Đen Đường Đen",         BaseUom = "g",   MinStockAlert = 1200, Description = "Trân châu dẻo nấu đường đen" },
            new() { IngredientCode = "ING_TRANCHAU_TRANG", IngredientName = "Trân Châu Trắng Giòn 3Q",         BaseUom = "g",   MinStockAlert = 1000, Description = "Topping trân châu trắng ăn liền" },
            new() { IngredientCode = "ING_MATCHA",         IngredientName = "Bột Matcha Uji Nhật Bản",         BaseUom = "g",   MinStockAlert = 400,  Description = "Bột trà xanh matcha nguyên chất" },
            new() { IngredientCode = "ING_CACAO",          IngredientName = "Bột Cacao Nguyên Chất Bỉ",        BaseUom = "g",   MinStockAlert = 500,  Description = "Bột cacao pha đá xay & bánh" },
            new() { IngredientCode = "ING_SYRUP_DAO",      IngredientName = "Syrup Đào Torani",                BaseUom = "ml",  MinStockAlert = 600,  Description = "Siro hương đào" },
            new() { IngredientCode = "ING_SYRUP_VAI",      IngredientName = "Syrup Vải & Hoa Hồng Monin",      BaseUom = "ml",  MinStockAlert = 600,  Description = "Siro vải ngâm hoa hồng" },
            new() { IngredientCode = "ING_SYRUP_CARAMEL",  IngredientName = "Sốt Caramel Davinci",             BaseUom = "ml",  MinStockAlert = 500,  Description = "Sốt caramel pha Macchiato" },
            new() { IngredientCode = "ING_KEM_BEO",        IngredientName = "Kem Béo Thực Vật Rich's",         BaseUom = "ml",  MinStockAlert = 1500, Description = "Đánh kem cheese, kem muối, kem tươi" },
            new() { IngredientCode = "ING_BOT_PUDDING",    IngredientName = "Bột Pudding Trứng",               BaseUom = "g",   MinStockAlert = 600,  Description = "Nguyên liệu làm topping pudding" },
            new() { IngredientCode = "ING_DUONG_NUOC",     IngredientName = "Nước Đường Mía Tinh Luyện",       BaseUom = "ml",  MinStockAlert = 2000, Description = "Điều chỉnh độ ngọt 30%-100%" },
            new() { IngredientCode = "ING_THACH_CF",       IngredientName = "Thạch Cà Phê Làm Sẵn",            BaseUom = "g",   MinStockAlert = 800,  Description = "Topping thạch cà phê" },
            new() { IngredientCode = "ING_CROISSANT",      IngredientName = "Bánh Croissant Bơ Pháp",          BaseUom = "cai", MinStockAlert = 15,   Description = "Bánh nướng nóng phục vụ tại quầy" },
            new() { IngredientCode = "ING_TIRAMISU",       IngredientName = "Bánh Tiramisu Cà Phê (Phần)",     BaseUom = "cai", MinStockAlert = 12,   Description = "Bánh lạnh Tiramisu bảo quản tủ mát" },
            new() { IngredientCode = "ING_LY_NHUA",        IngredientName = "Ly Nhựa PET + Nắp + Ống Hút",     BaseUom = "cai", MinStockAlert = 200,  Description = "Bao bì đóng gói đồ uống" }
        };
        db.Ingredients.AddRange(ingredients);
        await db.SaveChangesAsync();
        var ingByCode = ingredients.ToDictionary(i => i.IngredientCode);

        var categories = new List<ProductCategory>
        {
            new() { CategoryCode = "CAT_CF_VN",   CategoryName = "Cà Phê Truyền Thống", DisplayOrder = 1, IsActive = true },
            new() { CategoryCode = "CAT_CF_ESP",  CategoryName = "Cà Phê Máy Espresso", DisplayOrder = 2, IsActive = true },
            new() { CategoryCode = "CAT_TRA_TC",  CategoryName = "Trà Trái Cây",        DisplayOrder = 3, IsActive = true },
            new() { CategoryCode = "CAT_TRA_SUA", CategoryName = "Trà Sữa Đặc Biệt",    DisplayOrder = 4, IsActive = true },
            new() { CategoryCode = "CAT_DX_BANH", CategoryName = "Đá Xay & Bánh Ngọt",  DisplayOrder = 5, IsActive = true }
        };
        db.ProductCategories.AddRange(categories);
        await db.SaveChangesAsync();
        var catByCode = categories.ToDictionary(c => c.CategoryCode);

        var productSpecs = new (string CatCode, string Code, string Name, string Desc, decimal BasePrice, bool IsActive, (string Size, string Temp, decimal Extra)[] Variants)[]
        {
            ("CAT_CF_VN",   "CF_SUA_DA",       "Cà Phê Sữa Đá",             "Cà phê phin Robusta đậm vị hòa quyện sữa đặc",       29000, true,  new[] { ("M", "ICED", 0m), ("L", "ICED", 6000m), ("M", "HOT", 0m) }),
            ("CAT_CF_VN",   "CF_DEN_DA",       "Cà Phê Đen Đá",             "Cà phê đen nguyên chất rang mộc Buôn Ma Thuột",      25000, true,  new[] { ("M", "ICED", 0m), ("L", "ICED", 5000m), ("M", "HOT", 0m) }),
            ("CAT_CF_VN",   "BAC_XIU",         "Bạc Xỉu Đá",                "Nhiều sữa tươi, sữa đặc thơm béo, thoảng hương cafe", 35000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 7000m), ("M", "HOT", 0m) }),
            ("CAT_CF_VN",   "CF_MUOI",         "Cà Phê Muối Kem Béo",       "Cà phê phin kết hợp lớp kem muối mặn ngọt hài hòa",   39000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 7000m) }),
            ("CAT_CF_ESP",  "ESP_AMERICANO",   "Americano",                 "Espresso Arabica Cầu Đất pha loãng thanh nhẹ",        39000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m), ("M", "HOT", 0m) }),
            ("CAT_CF_ESP",  "ESP_LATTE",       "Caffe Latte",               "Espresso kết hợp sữa tươi đánh mịn mượt mà",          49000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m), ("M", "HOT", 0m) }),
            ("CAT_CF_ESP",  "ESP_CAPPUCCINO",  "Cappuccino",                "Cân bằng hoàn hảo giữa Espresso, sữa nóng và bọt sữa",49000, true, new[] { ("M", "HOT", 0m),  ("M", "ICED", 0m) }),
            ("CAT_CF_ESP",  "ESP_CARAMEL_MAC", "Caramel Macchiato",         "Latte thơm ngậy phủ sốt caramel béo mịn",             55000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 10000m) }),
            ("CAT_TRA_TC",  "TRA_DAO",         "Trà Đào Cam Sả",            "Trà đen thanh mát kết hợp đào miếng giòn và sả tươi", 45000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m) }),
            ("CAT_TRA_TC",  "TRA_VAI",         "Trà Vải Hoa Hồng",          "Trà đen ủ lạnh thơm hương hoa hồng và vải ngọt",      45000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m) }),
            ("CAT_TRA_TC",  "TRA_SEN_VANG",    "Trà Sen Vàng Kem Cheese",   "Trà Oolong hạt sen phủ lớp kem cheese mặn béo",       49000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m) }),
            ("CAT_TRA_TC",  "TRA_MANG_CAU",    "Trà Mãng Cầu Mùa Hè",       "Món theo mùa hiện đang tạm ngừng phục vụ",            49000, false, new[] { ("M", "ICED", 0m) }),
            ("CAT_TRA_SUA", "TRA_SUA",         "Trà Sữa Oolong Trân Châu",  "Trà Oolong đậm vị, sữa tươi béo và trân châu đen",    45000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m) }),
            ("CAT_TRA_SUA", "TS_MATCHA",       "Trà Sữa Matcha Nhật Bản",   "Bột Matcha Uji thơm dịu hòa quyện sữa tươi thanh",    49000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m) }),
            ("CAT_TRA_SUA", "TS_KEM_CHEESE",   "Hồng Trà Sữa Kem Cheese",   "Hồng trà sữa truyền thống phủ lớp kem cheese đặc biệt",49000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 8000m) }),
            ("CAT_DX_BANH", "DX_MATCHA",       "Matcha Đá Xay Kem Tươi",    "Matcha xay mịn mát lạnh phủ kem tươi Whipping",       55000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 10000m) }),
            ("CAT_DX_BANH", "DX_CHOCO",        "Chocolate Đá Xay",          "Cacao Bỉ đậm đà xay nhuyễn phủ kem tươi",             55000, true, new[] { ("M", "ICED", 0m), ("L", "ICED", 10000m) }),
            ("CAT_DX_BANH", "BANH_CROISSANT",  "Bánh Croissant Bơ Pháp",    "Bánh sừng bò vỏ giòn xốp thơm bơ nóng hổi",           35000, true, new[] { ("M", "HOT", 0m) }),
            ("CAT_DX_BANH", "BANH_TIRAMISU",   "Bánh Tiramisu Cà Phê",      "Bánh Tiramisu mềm mịn thơm vị cà phê Espresso",       45000, true, new[] { ("M", "ICED", 0m) })
        };

        var products = new List<Product>();
        foreach (var ps in productSpecs)
        {
            var prod = new Product
            {
                CategoryId = catByCode[ps.CatCode].CategoryId,
                ProductCode = ps.Code,
                ProductName = ps.Name,
                Description = ps.Desc,
                BasePrice = ps.BasePrice,
                IsActive = ps.IsActive
            };
            foreach (var v in ps.Variants)
            {
                string suffix = v.Temp == "HOT" ? $"{v.Size}-HOT" : v.Size;
                prod.Variants.Add(new ProductVariant
                {
                    SkuCode = $"{ps.Code}-{suffix}",
                    Size = v.Size,
                    Temperature = v.Temp,
                    ExtraPrice = v.Extra,
                    IsActive = ps.IsActive
                });
            }
            products.Add(prod);
        }
        db.Products.AddRange(products);
        await db.SaveChangesAsync();

        var allVariants = products.SelectMany(p => p.Variants.Select(v => { v.Product = p; return v; })).ToList();
        var activeVariants = allVariants.Where(v => v.IsActive).ToList();

        // Toppings (8) + ToppingRecipeDetails
        var toppingSpecs = new (string Code, string Name, decimal Price, string IngCode, decimal Qty)[]
        {
            ("TOP_TC_DEN",     "Trân châu đen đường đen",  10000, "ING_TRANCHAU",       40),
            ("TOP_TC_TRANG",   "Trân châu trắng giòn 3Q",  10000, "ING_TRANCHAU_TRANG", 40),
            ("TOP_THACH_DAO",  "Thạch đào giòn",           10000, "ING_DAO_MIENG",      35),
            ("TOP_KEM_CHEESE", "Kem Cheese Macchiato",     12000, "ING_KEM_BEO",        40),
            ("TOP_PUDDING",    "Pudding trứng",            10000, "ING_BOT_PUDDING",    30),
            ("TOP_SHOT_ESP",   "Thêm Shot Espresso",       12000, "ING_ARABICA",        18),
            ("TOP_THACH_CF",   "Thạch cà phê",              8000, "ING_THACH_CF",       40),
            ("TOP_KEM_TUOI",   "Kem tươi Whipping",        10000, "ING_KEM_BEO",        35)
        };

        var toppings = new List<Topping>();
        foreach (var ts in toppingSpecs)
        {
            var ing = ingByCode[ts.IngCode];
            var top = new Topping
            {
                ToppingCode = ts.Code,
                ToppingName = ts.Name,
                Price = ts.Price,
                IsActive = true,
                RecipeDetails =
                [
                    new ToppingRecipeDetail
                    {
                        IngredientId = ing.IngredientId,
                        Quantity = ts.Qty,
                        Uom = ing.BaseUom
                    }
                ]
            };
            toppings.Add(top);
        }
        db.Toppings.AddRange(toppings);
        await db.SaveChangesAsync();
        var topByCode = toppings.ToDictionary(t => t.ToppingCode);

        // Recipes + RecipeVersions + RecipeDetails cho 100% biến thể
        var currentRecipeVersionByVariant = new Dictionary<int, RecipeVersion>();
        foreach (var v in allVariants)
        {
            var pCode = v.Product!.ProductCode;
            bool isL = v.Size == "L";
            bool isHot = v.Temperature == "HOT";

            var recipe = new Recipe
            {
                VariantId = v.VariantId,
                Description = $"Định mức BOM chuẩn cho {v.Product.ProductName} (Size {v.Size} - {(isHot ? "Nóng" : "Đá")})"
            };

            var ingredientsForVariant = BuildRecipeIngredients(pCode, isL, isHot);

            // Tạo 2 phiên bản công thức cho 2 món chủ lực (CF_SUA_DA-M, TRA_DAO-M) để kiểm thử quản lý version
            if (v.SkuCode is "CF_SUA_DA-M" or "TRA_DAO-M")
            {
                var v1 = new RecipeVersion
                {
                    VersionNumber = 1,
                    EffectiveFrom = nowUtc.AddDays(-90),
                    IsCurrent = false,
                    Note = "Phiên bản v1 giai đoạn khai trương"
                };
                foreach (var (ic, qty) in ingredientsForVariant)
                {
                    var ing = ingByCode[ic];
                    decimal oldQty = ic == "ING_LY_NHUA" ? qty : Math.Max(5m, Math.Round(qty * 0.9m, 1));
                    v1.Details.Add(new RecipeDetail { IngredientId = ing.IngredientId, Quantity = oldQty, Uom = ing.BaseUom });
                }
                recipe.Versions.Add(v1);

                var v2 = new RecipeVersion
                {
                    VersionNumber = 2,
                    EffectiveFrom = nowUtc.AddDays(-35),
                    IsCurrent = true,
                    Note = "Phiên bản v2 chuẩn hóa hương vị đậm đà 2026"
                };
                foreach (var (ic, qty) in ingredientsForVariant)
                {
                    var ing = ingByCode[ic];
                    v2.Details.Add(new RecipeDetail { IngredientId = ing.IngredientId, Quantity = qty, Uom = ing.BaseUom });
                }
                recipe.Versions.Add(v2);
            }
            else
            {
                var v1 = new RecipeVersion
                {
                    VersionNumber = 1,
                    EffectiveFrom = nowUtc.AddDays(-60),
                    IsCurrent = true,
                    Note = "Định mức chuẩn năm 2026"
                };
                foreach (var (ic, qty) in ingredientsForVariant)
                {
                    var ing = ingByCode[ic];
                    v1.Details.Add(new RecipeDetail { IngredientId = ing.IngredientId, Quantity = qty, Uom = ing.BaseUom });
                }
                recipe.Versions.Add(v1);
            }

            db.Recipes.Add(recipe);
        }
        await db.SaveChangesAsync();

        var loadedCurrentVersions = await db.RecipeVersions
            .Include(rv => rv.Recipe)
            .Include(rv => rv.Details)
            .Where(rv => rv.IsCurrent)
            .ToListAsync();
        foreach (var rv in loadedCurrentVersions)
        {
            currentRecipeVersionByVariant[rv.Recipe!.VariantId] = rv;
        }

        // ============================================================
        // PHÂN HỆ 4: KHÁCH HÀNG (25) & KHUYẾN MÃI (7)
        // ============================================================
        Console.WriteLine("[3/7] Nạp Khách hàng thành viên & Mã khuyến mãi...");

        var customerNames = new[]
        {
            // 3 DIAMOND
            "Nguyễn Minh Khang", "Trần Bảo Ngọc", "Lê Hoàng Phúc",
            // 5 GOLD
            "Phạm Thảo Vy", "Huỳnh Đức Anh", "Võ Khánh Linh", "Đặng Quốc Việt", "Bùi Phương Anh",
            // 7 SILVER
            "Đỗ Gia Bảo", "Ngô Thanh Trúc", "Dương Tuấn Kiệt", "Lý Nhật Hạ", "Vũ Hoàng Long", "Trịnh Mai Chi", "Phan Hữu Nghĩa",
            // 10 BRONZE (khách cuối 0 điểm)
            "Nguyễn Thị Hồng", "Trần Quang Hải", "Lê Mỹ Duyên", "Phạm Văn Đức", "Hoàng Lan Hương",
            "Võ Tấn Tài", "Đặng Ngọc Ánh", "Bùi Minh Trí", "Đỗ Quỳnh Như", "Khách Mới Thử Nghiệm"
        };

        var customers = new List<Customer>();
        for (int i = 0; i < customerNames.Length; i++)
        {
            // Điểm khởi đầu lịch sử trước 30 ngày để phân tầng chuẩn 4 hạng:
            // 3 DIAMOND (>=600), 5 GOLD (300-599), 7 SILVER (100-299), 10 BRONZE (0-99)
            int basePoints = i switch
            {
                < 3 => 480 + (3 - i) * 70,  // DIAMOND sau khi cộng thêm đơn 30 ngày
                < 8 => 220 + (8 - i) * 28,  // GOLD (300 - 599)
                < 15 => 70 + (15 - i) * 14, // SILVER (100 - 299)
                < 24 => 5 + (i - 15) * 4,   // BRONZE (10 - 90)
                _ => 0                       // BRONZE 0 điểm để test tích điểm từ đầu
            };
            decimal baseSpent = basePoints * 10000m;

            var cust = new Customer
            {
                PhoneNumber = $"0901000{(i + 1):D3}",
                FullName = customerNames[i],
                TotalPoints = basePoints,
                LifetimePoints = basePoints,
                TotalSpent = baseSpent,
                CreatedAt = nowUtc.AddDays(-120 + i * 4),
                IsActive = true
            };
            CustomerService.UpdateTier(cust);
            customers.Add(cust);
        }
        db.Customers.AddRange(customers);

        var promotions = new List<Promotion>
        {
            new() { PromotionCode = "WELCOME10", PromotionName = "Chào bạn mới - Giảm 10% (Tối đa 30k)", DiscountType = "PERCENT",      DiscountValue = 10,    MaxDiscountAmount = 30000, MinOrderAmount = 50000,  StartDate = nowUtc.AddDays(-45), EndDate = nowUtc.AddDays(60),  UsageLimit = 1000, UsedCount = 0,  IsActive = true },
            new() { PromotionCode = "CAFE20K",   PromotionName = "Giảm trực tiếp 20.000đ cho đơn từ 80k", DiscountType = "FIXED_AMOUNT", DiscountValue = 20000, MaxDiscountAmount = null,  MinOrderAmount = 80000,  StartDate = nowUtc.AddDays(-30), EndDate = nowUtc.AddDays(45),  UsageLimit = 500,  UsedCount = 0,  IsActive = true },
            new() { PromotionCode = "BOGO_WEEK", PromotionName = "Mua 1 Tặng 1 - Tặng món giá thấp nhất", DiscountType = "BUY1_GET1",    DiscountValue = 0,     MaxDiscountAmount = null,  MinOrderAmount = 60000,  StartDate = nowUtc.AddDays(-20), EndDate = nowUtc.AddDays(30),  UsageLimit = 500,  UsedCount = 0,  IsActive = true },
            new() { PromotionCode = "VIP25",     PromotionName = "Tri ân Hội viên - Giảm 25% đơn từ 150k",DiscountType = "PERCENT",      DiscountValue = 25,    MaxDiscountAmount = 50000, MinOrderAmount = 150000, StartDate = nowUtc.AddDays(-15), EndDate = nowUtc.AddDays(90),  UsageLimit = null, UsedCount = 0,  IsActive = true },
            new() { PromotionCode = "FLASH50",   PromotionName = "Flash Sale 50k (Đã hết lượt)",          DiscountType = "FIXED_AMOUNT", DiscountValue = 50000, MaxDiscountAmount = null,  MinOrderAmount = 120000, StartDate = nowUtc.AddDays(-10), EndDate = nowUtc.AddDays(10),  UsageLimit = 20,   UsedCount = 20, IsActive = true },
            new() { PromotionCode = "SPRING15",  PromotionName = "Ưu đãi đầu mùa - Giảm 15% (Hết hạn)",   DiscountType = "PERCENT",      DiscountValue = 15,    MaxDiscountAmount = 40000, MinOrderAmount = 60000,  StartDate = nowUtc.AddDays(-75), EndDate = nowUtc.AddDays(-5),  UsageLimit = 200,  UsedCount = 87, IsActive = true },
            new() { PromotionCode = "PAUSE15",   PromotionName = "Khuyến mãi giờ vàng (Tạm ngưng)",       DiscountType = "PERCENT",      DiscountValue = 15,    MaxDiscountAmount = 25000, MinOrderAmount = 50000,  StartDate = nowUtc.AddDays(-10), EndDate = nowUtc.AddDays(30),  UsageLimit = 100,  UsedCount = 14, IsActive = false }
        };
        db.Promotions.AddRange(promotions);
        await db.SaveChangesAsync();
        var activePromos = promotions.Take(4).ToList();

        // ============================================================
        // KHỞI TẠO TỒN KHO CHI NHÁNH BAN ĐẦU (TRƯỚC 31 NGÀY)
        // ============================================================
        Console.WriteLine("[4/7] Khởi tạo tồn kho chi nhánh & Nhà cung cấp...");

        var stockMap = new Dictionary<(int BranchId, int IngId), BranchInventory>();
        var invTxBuffer = new List<InventoryTransaction>();

        var initDate = nowUtc.AddDays(-31);
        foreach (var b in branches)
        {
            decimal branchScale = b.BranchCode switch
            {
                "BR01" => 3.2m,
                "BR02" => 2.2m,
                "BR03" => 1.5m,
                _ => 0m
            };

            foreach (var ing in ingredients)
            {
                decimal initQty = b.IsActive ? Math.Round(ing.MinStockAlert * 25m * branchScale, 0) : 0m;
                var bi = new BranchInventory
                {
                    BranchId = b.BranchId,
                    IngredientId = ing.IngredientId,
                    QuantityOnHand = initQty,
                    ReservedQuantity = 0,
                    UpdatedAt = initDate
                };
                db.BranchInventories.Add(bi);
                stockMap[(b.BranchId, ing.IngredientId)] = bi;

                if (initQty > 0)
                {
                    invTxBuffer.Add(new InventoryTransaction
                    {
                        BranchId = b.BranchId,
                        IngredientId = ing.IngredientId,
                        TransactionType = "INITIAL_STOCK",
                        QuantityChange = initQty,
                        BalanceAfter = initQty,
                        ReferenceType = "INITIAL",
                        ReferenceId = $"INIT-{b.BranchCode}",
                        Note = $"Khởi tạo tồn kho đầu kỳ tại {b.BranchName}",
                        CreatedAt = initDate,
                        CreatedByUserId = userByUsername["admin"].UserId
                    });
                }
            }
        }
        await db.SaveChangesAsync();

        // ============================================================
        // PHÂN HỆ 6A: NHÀ CUNG CẤP & BẢNG GIÁ CUNG ỨNG
        // ============================================================
        var suppliers = new List<Supplier>
        {
            new() { SupplierCode = "NCC-CP01", SupplierName = "Công Ty TNHH Cà Phê Cao Nguyên", ContactPerson = "Nguyễn Văn Hùng", Phone = "0901234567", Email = "supply@caonguyen.vn", Address = "Km 12, QL 14, TP. Buôn Ma Thuột, Đắk Lắk", TaxCode = "6001234567", Note = "NCC chiến lược hạt Robusta & Arabica rang mộc", IsActive = true, CreatedAt = nowUtc.AddDays(-180) },
            new() { SupplierCode = "NCC-SL02", SupplierName = "Công Ty CP Sữa Tươi Dalat Fresh", ContactPerson = "Trần Thị Mai", Phone = "0918765432", Email = "kinhdoanh@dalatfresh.vn", Address = "25 Đường 3/4, TP. Đà Lạt, Lâm Đồng", TaxCode = "5801987654", Note = "Giao hàng lạnh mỗi 2 ngày: Sữa tươi, sữa đặc, kem béo", IsActive = true, CreatedAt = nowUtc.AddDays(-170) },
            new() { SupplierCode = "NCC-TR03", SupplierName = "Công Ty Nông Sản Trà & Pha Chế Bảo Lộc", ContactPerson = "Lê Thị Kim Oanh", Phone = "0937555888", Email = "order@trabaoloc.vn", Address = "102 Trần Phú, TP. Bảo Lộc, Lâm Đồng", TaxCode = "5802456111", Note = "Trà đen, Oolong, Matcha, Syrup, Đào ngâm, Trân châu", IsActive = true, CreatedAt = nowUtc.AddDays(-160) },
            new() { SupplierCode = "NCC-BB04", SupplierName = "Công Ty Bao Bì & Bánh F&B Sài Gòn", ContactPerson = "Lê Hoàng Quân", Phone = "0982334455", Email = "sales@baobifnb.com", Address = "150 Kinh Dương Vương, Q. Bình Tân, TP.HCM", TaxCode = "0312456789", Note = "Ly nhựa PET, ống hút, đá viên, bánh ngọt đông lạnh", IsActive = true, CreatedAt = nowUtc.AddDays(-150) },
            new() { SupplierCode = "NCC-OLD05", SupplierName = "Cơ Sở Nguyên Liệu Minh Phát (Tạm ngưng)", ContactPerson = "Vũ Minh Phát", Phone = "0908111222", Email = "minhphat@gmail.com", Address = "44 Âu Cơ, Q. Tân Phú, TP.HCM", TaxCode = "0309998877", Note = "Tạm ngưng hợp tác do giao hàng trễ tiến độ", IsActive = false, CreatedAt = nowUtc.AddDays(-240) }
        };
        db.Suppliers.AddRange(suppliers);
        await db.SaveChangesAsync();

        var supByCode = suppliers.ToDictionary(s => s.SupplierCode);
        var supIngSpecs = new (string SupCode, string IngCode, decimal Price, string PkgUom, decimal Factor, decimal Moq, int Lead, bool Pref)[]
        {
            ("NCC-CP01", "ING_ROBUSTA",        185000, "Bao 1kg",           1000,  5,  2, true),
            ("NCC-CP01", "ING_ARABICA",        295000, "Bao 1kg",           1000,  3,  2, true),
            ("NCC-CP01", "ING_CACAO",          220000, "Gói 1kg",           1000,  2,  2, true),
            ("NCC-CP01", "ING_THACH_CF",        65000, "Hộp 1kg",           1000,  3,  1, true),
            ("NCC-SL02", "ING_SUATUOI",         34000, "Hộp 1L",            1000, 12,  1, true),
            ("NCC-SL02", "ING_SUADAC",          28000, "Lon 380ml",          380, 24,  1, true),
            ("NCC-SL02", "ING_KEM_BEO",         78000, "Hộp 1L",            1000,  6,  1, true),
            ("NCC-SL02", "ING_BOT_PUDDING",    115000, "Gói 1kg",           1000,  2,  2, true),
            ("NCC-TR03", "ING_TRA_DEN",        140000, "Gói 1kg (Ủ 10L)",  10000,  2,  2, true),
            ("NCC-TR03", "ING_TRA_OOLONG",     195000, "Gói 1kg (Ủ 10L)",  10000,  2,  2, true),
            ("NCC-TR03", "ING_MATCHA",         480000, "Gói 500g",           500,  2,  3, true),
            ("NCC-TR03", "ING_DAO_MIENG",       58000, "Lon 820g",           820, 12,  2, true),
            ("NCC-TR03", "ING_TRANCHAU",        42000, "Gói 1kg",           1000,  5,  1, true),
            ("NCC-TR03", "ING_TRANCHAU_TRANG",  68000, "Gói 1kg",           1000,  5,  1, true),
            ("NCC-TR03", "ING_SYRUP_DAO",      185000, "Chai 750ml",         750,  4,  2, true),
            ("NCC-TR03", "ING_SYRUP_VAI",      190000, "Chai 750ml",         750,  4,  2, true),
            ("NCC-TR03", "ING_SYRUP_CARAMEL",  210000, "Chai 750ml",         750,  3,  2, true),
            ("NCC-TR03", "ING_DUONG_NUOC",      45000, "Can 2L",            2000,  5,  1, true),
            ("NCC-BB04", "ING_DA_VIEN",         22000, "Bao 20kg",         20000,  5,  1, true),
            ("NCC-BB04", "ING_CROISSANT",       18000, "Hộp 10 cái",          10,  3,  1, true),
            ("NCC-BB04", "ING_TIRAMISU",        24000, "Khay 10 phần",        10,  2,  1, true),
            ("NCC-BB04", "ING_LY_NHUA",        110000, "Thùng 100 bộ",       100,  5,  1, true),
            // Giá đối chiếu từ NCC phụ để test so sánh nhà cung cấp
            ("NCC-TR03", "ING_ROBUSTA",        195000, "Bao 1kg",           1000,  5,  3, false),
            ("NCC-BB04", "ING_DUONG_NUOC",      48000, "Can 2L",            2000,  5,  2, false),
            ("NCC-OLD05", "ING_TRANCHAU",       46000, "Gói 1kg",           1000, 10,  4, false),
            ("NCC-OLD05", "ING_LY_NHUA",       118000, "Thùng 100 bộ",       100, 10,  4, false)
        };

        foreach (var si in supIngSpecs)
        {
            db.SupplierIngredients.Add(new SupplierIngredient
            {
                SupplierId = supByCode[si.SupCode].SupplierId,
                IngredientId = ingByCode[si.IngCode].IngredientId,
                SupplyPrice = si.Price,
                PackageUom = si.PkgUom,
                ConversionFactor = si.Factor,
                MinOrderQuantity = si.Moq,
                LeadTimeDays = si.Lead,
                IsPreferred = si.Pref
            });
        }
        await db.SaveChangesAsync();

        // ============================================================
        // PHÂN HỆ 5: CA LÀM VIỆC & ~2.000 ĐƠN HÀNG (30 NGÀY)
        // ============================================================
        Console.WriteLine("[5/7] Sinh lịch sử 30 ngày Ca làm việc, Đơn hàng, Thanh toán, KDS & Hoàn tiền...");

        var cashierPoolByBranch = new Dictionary<int, UserAccount[]>
        {
            [br1.BranchId] = [userByUsername["cashier1"], userByUsername["cashier1b"]],
            [br2.BranchId] = [userByUsername["cashier2"]],
            [br3.BranchId] = [userByUsername["cashier3"]]
        };

        // Nhóm sản phẩm theo khung giờ để biểu đồ Top món theo giờ sinh động
        var morningVariants = activeVariants.Where(v => v.Product!.CategoryId == catByCode["CAT_CF_VN"].CategoryId || v.Product.CategoryId == catByCode["CAT_CF_ESP"].CategoryId).ToList();
        var lunchVariants = activeVariants.Where(v => v.Product!.CategoryId == catByCode["CAT_TRA_TC"].CategoryId || v.Product.CategoryId == catByCode["CAT_TRA_SUA"].CategoryId || v.Product.ProductCode == "CF_SUA_DA").ToList();
        var eveningVariants = activeVariants.Where(v => v.Product!.CategoryId == catByCode["CAT_TRA_SUA"].CategoryId || v.Product.CategoryId == catByCode["CAT_DX_BANH"].CategoryId || v.Product.CategoryId == catByCode["CAT_TRA_TC"].CategoryId).ToList();

        var sugarOptions = new[] { "100%", "70%", "50%", "30%", "0%" };
        var iceOptions = new[] { "100%", "70%", "50%", "Không đá" };
        var notesPool = new[] { "", "", "", "", "Ít ngọt giúp mình", "Để riêng đá", "Nhiều bọt sữa", "Không lấy ống hút", "Bọc mang đi kỹ" };

        var allSeededShifts = new List<WorkShift>();
        var candidateRefundOrders = new List<(Order Order, Payment Payment, WorkShift Shift)>();
        int globalOrderSeq = 1;
        int totalOrdersCreated = 0;

        // Vòng lặp 30 ngày: từ (localToday - 29 ngày) đến localToday
        for (int dayOffset = -29; dayOffset <= 0; dayOffset++)
        {
            var targetLocalDate = localToday.AddDays(dayOffset);
            bool isToday = dayOffset == 0;
            bool isWeekend = targetLocalDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

            foreach (var branch in activeBranches)
            {
                var cashiers = cashierPoolByBranch[branch.BranchId];
                var morningCashier = cashiers[0];
                var afternoonCashier = cashiers.Length > 1 ? cashiers[1] : cashiers[0];

                // Ca sáng: 06:30 - 14:30 VN (UTC = -7h)
                var morningStartUtc = targetLocalDate.AddHours(6).AddMinutes(30).AddHours(-7);
                var morningEndUtc = targetLocalDate.AddHours(14).AddMinutes(30).AddHours(-7);
                var afternoonStartUtc = morningEndUtc;
                var afternoonEndUtc = targetLocalDate.AddHours(22).AddMinutes(30).AddHours(-7);

                bool isMorningOpen = isToday && localNow.Hour < 15;
                bool isAfternoonOpen = isToday && localNow.Hour >= 15;

                var morningShift = new WorkShift
                {
                    ShiftCode = $"CA{targetLocalDate:yyMMdd}-{branch.BranchCode}-S",
                    BranchId = branch.BranchId,
                    CashierUserId = morningCashier.UserId,
                    CashierName = morningCashier.Employee!.FullName,
                    ShiftName = "Ca Sáng",
                    StartTime = morningStartUtc,
                    EndTime = isMorningOpen ? null : morningEndUtc,
                    OpeningCash = branch.BranchCode == "BR01" ? 2000000m : 1500000m,
                    Status = isMorningOpen ? "OPEN" : "CLOSED",
                    Notes = isMorningOpen ? "Ca sáng đang hoạt động" : "Bàn giao tiền mặt ca sáng"
                };
                db.WorkShifts.Add(morningShift);

                WorkShift? afternoonShift = null;
                if (!isToday || localNow.Hour >= 15)
                {
                    afternoonShift = new WorkShift
                    {
                        ShiftCode = $"CA{targetLocalDate:yyMMdd}-{branch.BranchCode}-C",
                        BranchId = branch.BranchId,
                        CashierUserId = afternoonCashier.UserId,
                        CashierName = afternoonCashier.Employee!.FullName,
                        ShiftName = "Ca Chiều",
                        StartTime = afternoonStartUtc,
                        EndTime = isAfternoonOpen ? null : afternoonEndUtc,
                        OpeningCash = branch.BranchCode == "BR01" ? 2000000m : 1500000m,
                        Status = isAfternoonOpen ? "OPEN" : "CLOSED",
                        Notes = isAfternoonOpen ? "Ca chiều đang hoạt động" : "Kết ca cuối ngày"
                    };
                    db.WorkShifts.Add(afternoonShift);
                }

                await db.SaveChangesAsync();
                allSeededShifts.Add(morningShift);
                if (afternoonShift != null) allSeededShifts.Add(afternoonShift);

                // Sinh đơn hàng theo từng khung giờ hoạt động (07:00 - 21:59 giờ VN)
                int maxLocalHour = isToday ? Math.Min(21, Math.Max(7, localNow.Hour - 1)) : 21;

                for (int localHour = 7; localHour <= maxLocalHour; localHour++)
                {
                    int ordersInHour = CalculateHourlyOrderCount(branch.BranchCode, localHour, isWeekend, dayOffset, rng);
                    var currentShift = (localHour < 15 || afternoonShift == null) ? morningShift : afternoonShift;
                    var cashier = (localHour < 15 || afternoonShift == null) ? morningCashier : afternoonCashier;

                    for (int k = 0; k < ordersInHour; k++)
                    {
                        int minute = rng.Next(0, 60);
                        int second = rng.Next(0, 60);
                        var createdAtUtc = targetLocalDate.AddHours(localHour).AddMinutes(minute).AddSeconds(second).AddHours(-7);
                        if (createdAtUtc > nowUtc.AddMinutes(-20))
                        {
                            createdAtUtc = nowUtc.AddMinutes(-20 - rng.Next(1, 30));
                        }

                        // ~1% đơn bị hủy
                        bool isCancelled = !isToday && rng.NextDouble() < 0.008;

                        var (order, payment, receipt) = CreateSingleOrder(
                            branch, cashier, currentShift, createdAtUtc, localHour,
                            morningVariants, lunchVariants, eveningVariants,
                            topByCode, customers, activePromos,
                            currentRecipeVersionByVariant, sugarOptions, iceOptions, notesPool,
                            isCancelled ? "CANCELLED" : "SERVED",
                            isCancelled ? "CANCELLED" : "SERVED",
                            ref globalOrderSeq, rng);

                        db.Orders.Add(order);
                        totalOrdersCreated++;

                        if (!isCancelled)
                        {
                            // Cập nhật doanh thu ca
                            if (payment.PaymentMethod == "CASH")
                                currentShift.CashSales += order.FinalAmount;
                            else
                                currentShift.VietQrSales += order.FinalAmount;

                            currentShift.TotalSales += order.FinalAmount;
                            currentShift.TotalOrders += 1;
                            currentShift.ExpectedClosingCash = currentShift.OpeningCash + currentShift.CashSales;

                            // Lưu Payment & Receipt sau khi Order có OrderId -> gom vào navigation hoặc save theo batch
                            order.Payments.Add(payment);

                            // Trừ tồn kho theo BOM + Topping (chỉ trừ nếu còn đủ để giữ CK_BranchInventory_NonNegative)
                            ApplyInventoryConsumption(
                                order, branch.BranchId, currentRecipeVersionByVariant,
                                stockMap, invTxBuffer, createdAtUtc, cashier.UserId,
                                logTransactions: dayOffset >= -6); // Ghi chi tiết thẻ kho 7 ngày gần nhất để bảng gọn & đủ 500+ dòng mới nhất

                            if (dayOffset >= -14 && dayOffset <= -1 && candidateRefundOrders.Count < 40 && rng.NextDouble() < 0.04)
                            {
                                candidateRefundOrders.Add((order, payment, currentShift));
                            }
                        }

                        // Save định kỳ và tạo OrderReceipt khớp OrderId
                        if (!isCancelled)
                        {
                            order.Note = string.IsNullOrEmpty(order.Note) ? null : order.Note;
                            // Gắn tạm receipt vào danh sách chờ sau SaveChanges của ngày
                            _pendingReceipts.Add((order, receipt));
                        }
                    }
                }

                // Kết ca đối với các ca đã đóng (có tạo vài ca thừa/thiếu tiền để kiểm thử đối soát Z-Report)
                FinalizeClosedShift(morningShift, dayOffset, branch.BranchCode, isMorning: true);
                if (afternoonShift != null)
                {
                    FinalizeClosedShift(afternoonShift, dayOffset, branch.BranchCode, isMorning: false);
                }

                await db.SaveChangesAsync();

                // Lưu OrderReceipts tương ứng cho các đơn vừa sinh
                if (_pendingReceipts.Count > 0)
                {
                    foreach (var (ord, rec) in _pendingReceipts)
                    {
                        rec.OrderId = ord.OrderId;
                        db.OrderReceipts.Add(rec);
                    }
                    _pendingReceipts.Clear();
                    await db.SaveChangesAsync();
                }
            }
        }

        // Thêm 6 đơn KDS đang hoạt động (trong 2-15 phút gần nhất) để màn hình KDS sống động ngay khi mở app
        var kdsSpecs = new (Branch Branch, string OrderStatus, string[] ItemStatuses, int MinutesAgo, string Note)[]
        {
            (br1, "PAID",      ["QUEUED", "QUEUED"],     2, "Khách đợi lấy nhanh"),
            (br1, "PAID",      ["QUEUED"],               5, "Để riêng đá giúp khách"),
            (br1, "PREPARING", ["PREPARING", "QUEUED"],  8, "Đang pha chế quầy 1"),
            (br1, "READY",     ["READY", "READY"],      12, "Món đã xong, chờ gọi khách"),
            (br2, "PAID",      ["QUEUED", "QUEUED"],     3, "Khách ngồi bàn 04"),
            (br2, "PREPARING", ["PREPARING"],            7, "Ít đường 50%")
        };

        foreach (var ks in kdsSpecs)
        {
            var openShift = allSeededShifts.Last(s => s.BranchId == ks.Branch.BranchId && s.Status == "OPEN");
            var cashier = cashierPoolByBranch[ks.Branch.BranchId][0];
            var createdUtc = nowUtc.AddMinutes(-ks.MinutesAgo);

            var (order, payment, receipt) = CreateSingleOrder(
                ks.Branch, cashier, openShift, createdUtc, localNow.Hour,
                morningVariants, lunchVariants, eveningVariants,
                topByCode, customers, activePromos,
                currentRecipeVersionByVariant, sugarOptions, iceOptions, notesPool,
                ks.OrderStatus, ks.ItemStatuses[0],
                ref globalOrderSeq, rng, forcedItemCount: ks.ItemStatuses.Length);

            order.Note = ks.Note;
            for (int i = 0; i < order.Items.Count && i < ks.ItemStatuses.Length; i++)
            {
                order.Items[i].ItemStatus = ks.ItemStatuses[i];
            }

            order.Payments.Add(payment);
            db.Orders.Add(order);

            if (payment.PaymentMethod == "CASH") openShift.CashSales += order.FinalAmount;
            else openShift.VietQrSales += order.FinalAmount;
            openShift.TotalSales += order.FinalAmount;
            openShift.TotalOrders += 1;
            openShift.ExpectedClosingCash = openShift.OpeningCash + openShift.CashSales;

            ApplyInventoryConsumption(order, ks.Branch.BranchId, currentRecipeVersionByVariant, stockMap, invTxBuffer, createdUtc, cashier.UserId, logTransactions: true);
            await db.SaveChangesAsync();

            receipt.OrderId = order.OrderId;
            db.OrderReceipts.Add(receipt);
            await db.SaveChangesAsync();
            totalOrdersCreated++;
        }

        // Hoàn tiền (12 giao dịch: 6 toàn phần REFUNDED, 6 một phần PARTIALLY_REFUNDED)
        var refundReasons = new[]
        {
            "Khách đổi ý trước khi pha chế",
            "Nhân viên nhập nhầm size đồ uống",
            "Khách phản hồi đồ uống quá ngọt, hoàn tiền 1 ly",
            "Chuyển khoản VietQR bị trùng giao dịch",
            "Khách báo dị ứng sữa tươi, trả lại món chưa dùng",
            "Hết topping khách yêu cầu, hoàn tiền phần chênh lệch"
        };

        int refundsCreated = 0;
        foreach (var (ord, pay, shift) in candidateRefundOrders.Take(12))
        {
            bool isFull = refundsCreated % 2 == 0;
            decimal refundAmt = isFull
                ? ord.FinalAmount
                : Math.Max(15000m, Math.Round((ord.FinalAmount * 0.45m) / 1000m, 0) * 1000m);
            if (refundAmt >= ord.FinalAmount) { isFull = true; refundAmt = ord.FinalAmount; }

            var managerUser = ord.BranchId == br1.BranchId ? userByUsername["manager1"]
                            : ord.BranchId == br2.BranchId ? userByUsername["manager2"]
                            : userByUsername["manager3"];

            var refundTime = ord.CreatedAt.AddMinutes(15);
            db.OrderRefunds.Add(new OrderRefund
            {
                OrderId = ord.OrderId,
                PaymentId = pay.PaymentId,
                RefundAmount = refundAmt,
                RefundMethod = pay.PaymentMethod,
                RefundReason = refundReasons[refundsCreated % refundReasons.Length],
                Status = "COMPLETED",
                ProcessedByUserId = managerUser.UserId,
                ProcessedByName = managerUser.Employee!.FullName,
                RefundedAt = refundTime
            });

            ord.OrderStatus = isFull ? "REFUNDED" : "PARTIALLY_REFUNDED";

            if (pay.PaymentMethod == "CASH")
            {
                shift.CashSales = Math.Max(0, shift.CashSales - refundAmt);
                shift.ExpectedClosingCash = Math.Max(0, shift.OpeningCash + shift.CashSales);
                if (shift.ActualClosingCash.HasValue)
                {
                    shift.ActualClosingCash = shift.ExpectedClosingCash + (shift.DifferenceAmount ?? 0);
                }
            }
            else
            {
                shift.VietQrSales = Math.Max(0, shift.VietQrSales - refundAmt);
            }
            shift.TotalSales = Math.Max(0, shift.TotalSales - refundAmt);

            if (ord.CustomerId.HasValue)
            {
                var c = customers.FirstOrDefault(x => x.CustomerId == ord.CustomerId.Value);
                if (c != null)
                {
                    int revertPts = (int)(refundAmt / 10000m);
                    c.TotalPoints = Math.Max(0, c.TotalPoints - revertPts);
                    c.LifetimePoints = Math.Max(0, c.LifetimePoints - revertPts);
                    c.TotalSpent = Math.Max(0, c.TotalSpent - refundAmt);
                    CustomerService.UpdateTier(c);
                }
            }

            // Hoàn nhập kho cho các đơn hoàn toàn phần
            if (isFull && ord.Items.Count > 0)
            {
                var firstItem = ord.Items[0];
                if (currentRecipeVersionByVariant.TryGetValue(firstItem.VariantId, out var rv))
                {
                    foreach (var d in rv.Details)
                    {
                        var st = stockMap[(ord.BranchId, d.IngredientId)];
                        decimal addBack = d.Quantity * firstItem.Quantity;
                        st.QuantityOnHand += addBack;
                        st.UpdatedAt = refundTime;
                        invTxBuffer.Add(new InventoryTransaction
                        {
                            BranchId = ord.BranchId,
                            IngredientId = d.IngredientId,
                            TransactionType = "REFUND_RESTOCK",
                            QuantityChange = addBack,
                            BalanceAfter = st.QuantityOnHand,
                            ReferenceType = "REFUND",
                            ReferenceId = ord.OrderNumber,
                            Note = $"Hoàn nhập kho do hoàn tiền đơn #{ord.OrderNumber}",
                            CreatedAt = refundTime,
                            CreatedByUserId = managerUser.UserId
                        });
                    }
                }
            }

            refundsCreated++;
        }
        await db.SaveChangesAsync();

        // ============================================================
        // PHÂN HỆ 6B: ĐƠN ĐẶT HÀNG MUA (PO) & TIẾP NHẬN QC (GRN)
        // ============================================================
        Console.WriteLine("[6/7] Nạp Đơn đặt hàng (PO) & Phiếu tiếp nhận kiểm định QC...");

        await SeedProcurementAsync(db, br1, br2, br3, supByCode, ingByCode, userByUsername, stockMap, invTxBuffer, nowUtc);

        // ============================================================
        // PHÂN HỆ 7: ĐIỀU CHUYỂN KHO LIÊN CHI NHÁNH & ĐIỀU CHỈNH TỒN KHO
        // ============================================================
        Console.WriteLine("[7/7] Nạp Phiếu điều chuyển kho (7 trạng thái), Kiểm kê & Thẻ kho...");

        await SeedStockTransfersAndAdjustmentsAsync(db, br1, br2, br3, ingByCode, userByUsername, stockMap, invTxBuffer, nowUtc);

        // Ghi toàn bộ thẻ kho tích lũy
        db.InventoryTransactions.AddRange(invTxBuffer);
        await db.SaveChangesAsync();

        // ============================================================
        // IN BÁO CÁO TÓM TẮT KẾT QUẢ NẠP DỮ LIỆU
        // ============================================================
        Console.WriteLine();
        Console.WriteLine("============================================================");
        Console.WriteLine("  HOÀN TẤT NẠP BỘ DỮ LIỆU MẪU THÀNH CÔNG!");
        Console.WriteLine("============================================================");
        Console.WriteLine($"  - Chi nhánh (Branches)              : {await db.Branches.CountAsync()} (3 hoạt động, 1 tạm ngưng)");
        Console.WriteLine($"  - Vai trò / Nhân viên / Tài khoản   : {await db.Roles.CountAsync()} / {await db.Employees.CountAsync()} / {await db.UserAccounts.CountAsync()}");
        Console.WriteLine($"  - Danh mục / Sản phẩm / Biến thể    : {await db.ProductCategories.CountAsync()} / {await db.Products.CountAsync()} / {await db.ProductVariants.CountAsync()}");
        Console.WriteLine($"  - Topping / Nguyên liệu / BOM       : {await db.Toppings.CountAsync()} / {await db.Ingredients.CountAsync()} / {await db.RecipeVersions.CountAsync()} phiên bản");
        Console.WriteLine($"  - Khách hàng / Khuyến mãi           : {await db.Customers.CountAsync()} / {await db.Promotions.CountAsync()}");
        Console.WriteLine($"  - Ca làm việc (WorkShifts)          : {await db.WorkShifts.CountAsync()} (3 ca đang mở hôm nay)");
        Console.WriteLine($"  - Đơn hàng / Chi tiết / Topping     : {totalOrdersCreated} / {await db.OrderItems.CountAsync()} / {await db.OrderItemToppings.CountAsync()}");
        Console.WriteLine($"  - Thanh toán / Biên nhận / Hoàn tiền: {await db.Payments.CountAsync()} / {await db.OrderReceipts.CountAsync()} / {await db.OrderRefunds.CountAsync()}");
        Console.WriteLine($"  - Nhà cung cấp / Bảng giá / PO / GRN: {await db.Suppliers.CountAsync()} / {await db.SupplierIngredients.CountAsync()} / {await db.PurchaseOrders.CountAsync()} / {await db.GoodsReceipts.CountAsync()}");
        Console.WriteLine($"  - Phiếu điều chuyển / Thẻ kho       : {await db.StockTransfers.CountAsync()} / {await db.InventoryTransactions.CountAsync()}");
        Console.WriteLine("------------------------------------------------------------");
        Console.WriteLine("  Tài khoản đăng nhập mặc định (Mật khẩu chung: 123456):");
        Console.WriteLine("    admin (OWNER) | manager1..3 | cashier1..3 | barista1..3 | kho1..2 | staff_locked (Bị khóa)");
        Console.WriteLine("  Mã Voucher đang hiệu lực: WELCOME10 | CAFE20K | BOGO_WEEK | VIP25");
        Console.WriteLine("============================================================");
    }

    private static readonly List<(Order Order, OrderReceipt Receipt)> _pendingReceipts = [];

    private static List<(string IngCode, decimal Qty)> BuildRecipeIngredients(string productCode, bool isL, bool isHot)
    {
        var list = new List<(string, decimal)>();
        decimal s = isL ? 1.35m : 1.0m;

        switch (productCode)
        {
            case "CF_SUA_DA":
                list.Add(("ING_ROBUSTA", isL ? 35 : 25));
                list.Add(("ING_SUADAC", isL ? 50 : 40));
                if (!isHot) list.Add(("ING_DA_VIEN", isL ? 200 : 150));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "CF_DEN_DA":
                list.Add(("ING_ROBUSTA", isL ? 35 : 25));
                list.Add(("ING_DUONG_NUOC", isL ? 20 : 15));
                if (!isHot) list.Add(("ING_DA_VIEN", isL ? 200 : 150));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "BAC_XIU":
                list.Add(("ING_ROBUSTA", isL ? 20 : 15));
                list.Add(("ING_SUADAC", isL ? 60 : 50));
                list.Add(("ING_SUATUOI", isL ? 80 : 60));
                if (!isHot) list.Add(("ING_DA_VIEN", isL ? 200 : 150));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "CF_MUOI":
                list.Add(("ING_ROBUSTA", isL ? 30 : 22));
                list.Add(("ING_SUADAC", isL ? 35 : 25));
                list.Add(("ING_KEM_BEO", isL ? 45 : 35));
                list.Add(("ING_DA_VIEN", isL ? 180 : 140));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "ESP_AMERICANO":
                list.Add(("ING_ARABICA", isL ? 24 : 18));
                if (!isHot) list.Add(("ING_DA_VIEN", isL ? 200 : 150));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "ESP_LATTE":
            case "ESP_CAPPUCCINO":
                list.Add(("ING_ARABICA", isL ? 24 : 18));
                list.Add(("ING_SUATUOI", isL ? 200 : 150));
                if (!isHot) list.Add(("ING_DA_VIEN", isL ? 160 : 120));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "ESP_CARAMEL_MAC":
                list.Add(("ING_ARABICA", isL ? 24 : 18));
                list.Add(("ING_SUATUOI", isL ? 190 : 150));
                list.Add(("ING_SYRUP_CARAMEL", isL ? 30 : 20));
                list.Add(("ING_DA_VIEN", isL ? 160 : 120));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "TRA_DAO":
                list.Add(("ING_TRA_DEN", isL ? 150 : 120));
                list.Add(("ING_DAO_MIENG", isL ? 60 : 40));
                list.Add(("ING_SYRUP_DAO", isL ? 30 : 20));
                list.Add(("ING_DUONG_NUOC", isL ? 25 : 20));
                list.Add(("ING_DA_VIEN", isL ? 200 : 150));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "TRA_VAI":
            case "TRA_MANG_CAU":
                list.Add(("ING_TRA_DEN", isL ? 150 : 120));
                list.Add(("ING_SYRUP_VAI", isL ? 35 : 25));
                list.Add(("ING_DUONG_NUOC", isL ? 25 : 20));
                list.Add(("ING_DA_VIEN", isL ? 200 : 150));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "TRA_SEN_VANG":
                list.Add(("ING_TRA_OOLONG", isL ? 150 : 120));
                list.Add(("ING_KEM_BEO", isL ? 45 : 35));
                list.Add(("ING_DUONG_NUOC", isL ? 25 : 20));
                list.Add(("ING_DA_VIEN", isL ? 180 : 140));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "TRA_SUA":
                list.Add(("ING_TRA_OOLONG", isL ? 150 : 120));
                list.Add(("ING_SUADAC", isL ? 40 : 30));
                list.Add(("ING_SUATUOI", isL ? 100 : 80));
                list.Add(("ING_TRANCHAU", isL ? 50 : 40));
                list.Add(("ING_DA_VIEN", isL ? 200 : 150));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "TS_MATCHA":
                list.Add(("ING_MATCHA", isL ? 10 : 7));
                list.Add(("ING_SUATUOI", isL ? 160 : 120));
                list.Add(("ING_SUADAC", isL ? 35 : 25));
                list.Add(("ING_DA_VIEN", isL ? 180 : 140));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "TS_KEM_CHEESE":
                list.Add(("ING_TRA_DEN", isL ? 150 : 120));
                list.Add(("ING_SUATUOI", isL ? 100 : 80));
                list.Add(("ING_KEM_BEO", isL ? 50 : 40));
                list.Add(("ING_DA_VIEN", isL ? 180 : 140));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "DX_MATCHA":
                list.Add(("ING_MATCHA", isL ? 12 : 9));
                list.Add(("ING_SUATUOI", isL ? 120 : 90));
                list.Add(("ING_KEM_BEO", isL ? 50 : 40));
                list.Add(("ING_DA_VIEN", isL ? 240 : 180));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "DX_CHOCO":
                list.Add(("ING_CACAO", isL ? 25 : 18));
                list.Add(("ING_SUATUOI", isL ? 120 : 90));
                list.Add(("ING_KEM_BEO", isL ? 50 : 40));
                list.Add(("ING_DA_VIEN", isL ? 240 : 180));
                list.Add(("ING_LY_NHUA", 1));
                break;
            case "BANH_CROISSANT":
                list.Add(("ING_CROISSANT", 1));
                break;
            case "BANH_TIRAMISU":
                list.Add(("ING_TIRAMISU", 1));
                break;
            default:
                list.Add(("ING_ROBUSTA", Math.Round(25m * s, 0)));
                list.Add(("ING_LY_NHUA", 1));
                break;
        }
        return list;
    }

    private static int CalculateHourlyOrderCount(string branchCode, int localHour, bool isWeekend, int dayOffset, Random rng)
    {
        // Lưu lượng cơ sở theo khung giờ (giờ VN 07h - 21h)
        // Thiết kế để BR01 đạt cao điểm rõ rệt (12-18 đơn/giờ) ở sáng/trưa/tối và thấp điểm ở 14-16h
        double baseRate = branchCode switch
        {
            "BR01" => localHour switch
            {
                7 => 7,
                8 => 14,   // Cao điểm sáng văn phòng
                9 => 12,
                10 => 6,
                11 => 5,
                12 => 13,  // Cao điểm trưa
                13 => 10,
                14 => 2,   // Thấp điểm đầu chiều
                15 => 2,
                16 => 4,
                17 => 6,
                18 => 9,
                19 => 15,  // Cao điểm tối
                20 => 13,
                21 => 5,
                _ => 1
            },
            "BR02" => localHour switch
            {
                7 => 3,
                8 => 6,
                9 => 5,
                10 => 3,
                11 => 3,
                12 => 6,
                13 => 5,
                14 => 2,
                15 => 2,
                16 => 4,
                17 => 5,
                18 => 7,
                19 => 9,
                20 => 8,
                21 => 4,
                _ => 1
            },
            _ => localHour switch // BR03 ổn định mức vừa
            {
                7 => 1,
                8 => 3,
                9 => 2,
                10 => 1,
                11 => 1,
                12 => 3,
                13 => 2,
                14 => 1,
                15 => 1,
                16 => 2,
                17 => 2,
                18 => 3,
                19 => 4,
                20 => 3,
                21 => 1,
                _ => 0
            }
        };

        // Cuối tuần: sáng văn phòng giảm nhẹ ở BR01, nhưng chiều tối tăng mạnh đặc biệt ở BR02
        if (isWeekend)
        {
            if (branchCode == "BR01" && localHour is 8 or 9) baseRate *= 0.85;
            else if (branchCode == "BR02" && localHour >= 17) baseRate *= 1.55;
            else if (localHour >= 16) baseRate *= 1.3;
            else baseRate *= 1.1;
        }

        // 14 ngày gần nhất giữ đúng biên độ cao để Staffing Analytics và Dashboard 7/14 ngày rất sắc nét;
        // 16 ngày trước đó giữ ~60% tốc độ để tổng toàn bộ ~2.200-2.500 đơn (vừa nhanh vừa giàu dữ liệu)
        if (dayOffset < -14)
        {
            baseRate *= 0.55;
        }

        // Dao động tự nhiên +/- 20%
        double jitter = 0.85 + rng.NextDouble() * 0.30;
        return Math.Max(0, (int)Math.Round(baseRate * jitter));
    }

    private static (Order Order, Payment Payment, OrderReceipt Receipt) CreateSingleOrder(
        Branch branch,
        UserAccount cashier,
        WorkShift shift,
        DateTime createdAtUtc,
        int localHour,
        List<ProductVariant> morningVariants,
        List<ProductVariant> lunchVariants,
        List<ProductVariant> eveningVariants,
        Dictionary<string, Topping> topByCode,
        List<Customer> customers,
        List<Promotion> activePromos,
        Dictionary<int, RecipeVersion> recipeByVariant,
        string[] sugarOptions,
        string[] iceOptions,
        string[] notesPool,
        string orderStatus,
        string itemStatus,
        ref int orderSeq,
        Random rng,
        int? forcedItemCount = null)
    {
        // Giữ OrderNumber <= 24 ký tự để ReceiptNumber ("REC_" + OrderNumber) <= 28 <= 30
        string orderNumber = $"HD{createdAtUtc.AddHours(7):yyMMdd}-{branch.BranchCode}-{orderSeq++:D4}";

        var pool = localHour < 11 ? morningVariants
                 : localHour < 16 ? lunchVariants
                 : eveningVariants;

        int itemCount = forcedItemCount ?? (rng.NextDouble() < 0.58 ? 1 : (rng.NextDouble() < 0.78 ? 2 : 3));

        // ~12% đơn có gắn khách hàng thành viên, ưu tiên phân tầng tần suất để giữ chuẩn 3 DIAMOND / 5 GOLD / 7 SILVER / 10 BRONZE
        Customer? customer = null;
        if (rng.NextDouble() < 0.12)
        {
            double roll = rng.NextDouble();
            int custIdx = roll < 0.38 ? rng.Next(0, 3)   // DIAMOND hay mua nhất
                        : roll < 0.72 ? rng.Next(3, 8)   // GOLD
                        : roll < 0.93 ? rng.Next(8, 15)  // SILVER
                        : rng.Next(15, customers.Count - 1); // BRONZE (trừ khách cuối 0 điểm)
            var candidate = customers[custIdx];
            // Không để khách nhóm thấp bị cộng điểm vượt sang hạng cao hơn
            int maxPtsAllowed = custIdx switch
            {
                < 3 => 5000,
                < 8 => 560,
                < 15 => 280,
                _ => 85
            };
            if (candidate.LifetimePoints < maxPtsAllowed)
            {
                customer = candidate;
            }
        }

        var order = new Order
        {
            OrderNumber = orderNumber,
            BranchId = branch.BranchId,
            CashierUserId = cashier.UserId,
            CustomerId = customer?.CustomerId,
            ShiftId = shift.ShiftId,
            OrderType = rng.NextDouble() < 0.42 ? "DINE_IN" : "TAKE_AWAY",
            OrderStatus = orderStatus,
            TaxAmount = 0,
            CreatedAt = createdAtUtc
        };

        decimal subTotal = 0;
        var itemUnitPrices = new List<decimal>();

        for (int i = 0; i < itemCount; i++)
        {
            var variant = pool[rng.Next(pool.Count)];
            int qty = rng.NextDouble() < 0.85 ? 1 : 2;
            decimal drinkUnit = variant.Product!.BasePrice + variant.ExtraPrice;
            decimal toppingSumPerCup = 0;

            var orderItem = new OrderItem
            {
                VariantId = variant.VariantId,
                RecipeVersionId = recipeByVariant.TryGetValue(variant.VariantId, out var rv) ? rv.RecipeVersionId : null,
                Quantity = qty,
                SugarLevel = variant.Product.ProductCode.StartsWith("BANH_") ? "100%" : sugarOptions[rng.Next(sugarOptions.Length)],
                IceLevel = variant.Temperature == "HOT" || variant.Product.ProductCode.StartsWith("BANH_") ? "0%" : iceOptions[rng.Next(iceOptions.Length)],
                ItemStatus = itemStatus,
                Note = notesPool[rng.Next(notesPool.Length)]
            };

            // Gắn topping theo xác suất pairing thực tế để AI Topping Recommendation hoạt động sắc nét
            var chosenToppings = PickRealisticToppings(variant.Product.ProductCode, topByCode, rng);
            foreach (var top in chosenToppings)
            {
                orderItem.Toppings.Add(new OrderItemTopping
                {
                    ToppingId = top.ToppingId,
                    Quantity = 1,
                    UnitPrice = top.Price
                });
                toppingSumPerCup += top.Price;
            }

            decimal unitWithTopping = drinkUnit + toppingSumPerCup;
            orderItem.UnitPrice = unitWithTopping;
            orderItem.SubTotal = unitWithTopping * qty;
            subTotal += orderItem.SubTotal;
            itemUnitPrices.Add(unitWithTopping);

            order.Items.Add(orderItem);
        }

        // Áp dụng giảm giá (Voucher hoặc hạng thành viên) ~25% đơn hàng
        decimal discount = 0;
        if (orderStatus != "CANCELLED" && rng.NextDouble() < 0.16)
        {
            var eligiblePromos = activePromos
                .Where(p => subTotal >= p.MinOrderAmount && (!p.UsageLimit.HasValue || p.UsedCount < p.UsageLimit.Value - 10))
                .ToList();
            if (eligiblePromos.Count > 0)
            {
                var promo = eligiblePromos[rng.Next(eligiblePromos.Count)];
                if (promo.DiscountType == "PERCENT")
                {
                    discount = Math.Round(subTotal * promo.DiscountValue / 100m / 1000m, 0) * 1000m;
                    if (promo.MaxDiscountAmount.HasValue && discount > promo.MaxDiscountAmount.Value)
                        discount = promo.MaxDiscountAmount.Value;
                }
                else if (promo.DiscountType == "FIXED_AMOUNT")
                {
                    discount = promo.DiscountValue;
                }
                else if (promo.DiscountType == "BUY1_GET1" && order.Items.Sum(x => x.Quantity) >= 2)
                {
                    discount = itemUnitPrices.Min();
                }

                if (discount > 0 && subTotal - discount >= 10000m)
                {
                    order.PromotionCode = promo.PromotionCode;
                    promo.UsedCount++;
                }
                else
                {
                    discount = 0;
                }
            }
        }
        else if (orderStatus != "CANCELLED" && customer != null && customer.DiscountPercent > 0)
        {
            discount = Math.Round(subTotal * customer.DiscountPercent / 100m / 1000m, 0) * 1000m;
            if (subTotal - discount < 10000m) discount = 0;
        }

        decimal finalAmount = Math.Max(10000m, subTotal - discount);
        order.SubTotal = subTotal;
        order.DiscountAmount = discount;
        order.FinalAmount = finalAmount;

        // Tích điểm thành viên
        if (orderStatus != "CANCELLED" && customer != null)
        {
            int earned = (int)(finalAmount / 10000m);
            order.PointsEarned = earned;
            customer.TotalPoints += earned;
            customer.LifetimePoints += earned;
            customer.TotalSpent += finalAmount;
            CustomerService.UpdateTier(customer);
        }

        string payMethod = rng.NextDouble() < 0.55 ? "CASH" : "VIETQR";
        var payment = new Payment
        {
            PaymentMethod = payMethod,
            Amount = finalAmount,
            Status = "SUCCESS",
            TransactionCode = payMethod == "VIETQR" ? $"QR_{orderNumber}" : null,
            CashierUserId = cashier.UserId,
            PaidAt = createdAtUtc
        };

        decimal givenAmount = payMethod == "CASH"
            ? Math.Ceiling(finalAmount / 50000m) * 50000m
            : finalAmount;

        var receipt = new OrderReceipt
        {
            ReceiptNumber = $"REC_{orderNumber}",
            BranchId = branch.BranchId,
            CashierUserId = cashier.UserId,
            IssuedAt = createdAtUtc,
            TotalAmount = finalAmount,
            AmountPaid = givenAmount,
            ChangeAmount = Math.Max(0, givenAmount - finalAmount)
        };

        return (order, payment, receipt);
    }

    private static List<Topping> PickRealisticToppings(string productCode, Dictionary<string, Topping> topByCode, Random rng)
    {
        var result = new List<Topping>();
        if (productCode.StartsWith("BANH_")) return result;

        if (productCode is "TRA_SUA" or "TS_MATCHA" or "TS_KEM_CHEESE")
        {
            if (rng.NextDouble() < 0.55) result.Add(topByCode["TOP_TC_DEN"]);
            if (rng.NextDouble() < 0.32) result.Add(topByCode["TOP_KEM_CHEESE"]);
            if (result.Count < 2 && rng.NextDouble() < 0.22) result.Add(topByCode["TOP_PUDDING"]);
        }
        else if (productCode is "TRA_DAO" or "TRA_VAI" or "TRA_SEN_VANG")
        {
            if (rng.NextDouble() < 0.48) result.Add(topByCode["TOP_THACH_DAO"]);
            if (rng.NextDouble() < 0.35) result.Add(topByCode["TOP_TC_TRANG"]);
            if (result.Count == 0 && rng.NextDouble() < 0.20) result.Add(topByCode["TOP_KEM_CHEESE"]);
        }
        else if (productCode.StartsWith("CF_") || productCode.StartsWith("ESP_") || productCode == "BAC_XIU")
        {
            if (rng.NextDouble() < 0.34) result.Add(topByCode["TOP_SHOT_ESP"]);
            if (rng.NextDouble() < 0.24) result.Add(topByCode["TOP_THACH_CF"]);
            if (result.Count == 0 && rng.NextDouble() < 0.16) result.Add(topByCode["TOP_KEM_TUOI"]);
        }
        else if (productCode.StartsWith("DX_"))
        {
            if (rng.NextDouble() < 0.45) result.Add(topByCode["TOP_KEM_TUOI"]);
            if (rng.NextDouble() < 0.25) result.Add(topByCode["TOP_TC_DEN"]);
        }

        return result;
    }

    private static void ApplyInventoryConsumption(
        Order order,
        int branchId,
        Dictionary<int, RecipeVersion> recipeByVariant,
        Dictionary<(int BranchId, int IngId), BranchInventory> stockMap,
        List<InventoryTransaction> txBuffer,
        DateTime createdAtUtc,
        int userId,
        bool logTransactions)
    {
        foreach (var item in order.Items)
        {
            if (recipeByVariant.TryGetValue(item.VariantId, out var rv))
            {
                foreach (var detail in rv.Details)
                {
                    decimal qty = detail.Quantity * item.Quantity;
                    var stock = stockMap[(branchId, detail.IngredientId)];
                    if (stock.QuantityOnHand >= qty)
                    {
                        stock.QuantityOnHand -= qty;
                        stock.UpdatedAt = createdAtUtc;

                        if (logTransactions)
                        {
                            txBuffer.Add(new InventoryTransaction
                            {
                                BranchId = branchId,
                                IngredientId = detail.IngredientId,
                                TransactionType = "SALE_CONSUMPTION",
                                QuantityChange = -qty,
                                BalanceAfter = stock.QuantityOnHand,
                                ReferenceType = "ORDER",
                                ReferenceId = order.OrderNumber,
                                Note = $"Xuất kho bán hàng đơn #{order.OrderNumber}",
                                CreatedAt = createdAtUtc,
                                CreatedByUserId = userId
                            });
                        }
                    }
                }
            }
        }
    }

    private static void FinalizeClosedShift(WorkShift shift, int dayOffset, string branchCode, bool isMorning)
    {
        if (shift.Status != "CLOSED") return;

        decimal diff = 0;
        // Tạo xen kẽ vài ca thừa/thiếu tiền trong 10 ngày gần đây để kiểm thử Z-Report
        if (branchCode == "BR01" && dayOffset == -2 && !isMorning)
        {
            diff = 20000m;
            shift.Notes = "Thừa 20.000đ tiền lẻ khách không lấy tiền thối";
        }
        else if (branchCode == "BR01" && dayOffset == -5 && isMorning)
        {
            diff = -30000m;
            shift.Notes = "Thiếu 30.000đ do nhầm mệnh giá khi thối tiền, đã lập biên bản";
        }
        else if (branchCode == "BR02" && dayOffset == -3 && !isMorning)
        {
            diff = -15000m;
            shift.Notes = "Thiếu 15.000đ chi mua đá bổ sung chưa nhập phiếu";
        }
        else if (branchCode == "BR02" && dayOffset == -7 && isMorning)
        {
            diff = 10000m;
            shift.Notes = "Thừa 10.000đ tiền lẻ đầu ca";
        }
        else if (branchCode == "BR03" && dayOffset == -4 && !isMorning)
        {
            diff = -25000m;
            shift.Notes = "Chênh lệch kiểm quỹ cuối ca chiều";
        }

        shift.ExpectedClosingCash = shift.OpeningCash + shift.CashSales;
        shift.ActualClosingCash = Math.Max(0, shift.ExpectedClosingCash + diff);
        shift.DifferenceAmount = shift.ActualClosingCash - shift.ExpectedClosingCash;
    }

    private static async Task SeedProcurementAsync(
        CafeDbContext db,
        Branch br1, Branch br2, Branch br3,
        Dictionary<string, Supplier> supByCode,
        Dictionary<string, Ingredient> ingByCode,
        Dictionary<string, UserAccount> userByUsername,
        Dictionary<(int BranchId, int IngId), BranchInventory> stockMap,
        List<InventoryTransaction> txBuffer,
        DateTime nowUtc)
    {
        int adminId = userByUsername["admin"].UserId;
        int kho1Id = userByUsername["kho1"].UserId;
        int kho2Id = userByUsername["kho2"].UserId;
        int mgr3Id = userByUsername["manager3"].UserId;

        // Helper tạo PO + GRN
        async Task<PurchaseOrder> AddPoAsync(
            string code, string supCode, Branch branch, string status,
            DateTime orderDate, DateTime expectedDate, int creatorId, string note,
            (string IngCode, decimal Ordered, decimal Received, decimal UnitPrice)[] lines)
        {
            decimal sub = lines.Sum(l => l.Ordered * l.UnitPrice);
            decimal tax = Math.Round(sub * 0.08m, 0);
            var po = new PurchaseOrder
            {
                PoCode = code,
                SupplierId = supByCode[supCode].SupplierId,
                BranchId = branch.BranchId,
                Status = status,
                OrderDate = orderDate,
                ExpectedDeliveryDate = expectedDate,
                CreatedByUserId = creatorId,
                SubTotal = sub,
                TaxAmount = tax,
                DiscountAmount = 0,
                TotalAmount = sub + tax,
                Note = note
            };
            foreach (var l in lines)
            {
                var ing = ingByCode[l.IngCode];
                po.Details.Add(new PurchaseOrderDetail
                {
                    IngredientId = ing.IngredientId,
                    OrderedQuantity = l.Ordered,
                    ReceivedQuantity = l.Received,
                    UnitPrice = l.UnitPrice,
                    SubTotal = l.Ordered * l.UnitPrice,
                    Uom = ing.BaseUom
                });
            }
            db.PurchaseOrders.Add(po);
            await db.SaveChangesAsync();
            return po;
        }

        async Task AddGrnAsync(
            string grnCode, PurchaseOrder po, DateTime recDate, int recByUserId,
            string deliveryPerson, string invoiceNo, string note,
            (string IngCode, decimal Delivered, decimal Accepted, decimal Quarantined, decimal Rejected, string? RejectReason, decimal UnitPrice)[] lines)
        {
            var grn = new GoodsReceipt
            {
                ReceiptCode = grnCode,
                PoId = po.PoId,
                BranchId = po.BranchId,
                ReceivedDate = recDate,
                ReceivedByUserId = recByUserId,
                DeliveryPerson = deliveryPerson,
                InvoiceNumber = invoiceNo,
                TotalAcceptedAmount = lines.Sum(l => l.Accepted * l.UnitPrice),
                Note = note
            };
            foreach (var l in lines)
            {
                var ing = ingByCode[l.IngCode];
                grn.Details.Add(new GoodsReceiptDetail
                {
                    IngredientId = ing.IngredientId,
                    DeliveredQuantity = l.Delivered,
                    AcceptedQuantity = l.Accepted,
                    QuarantinedQuantity = l.Quarantined,
                    RejectedQuantity = l.Rejected,
                    RejectionReason = l.RejectReason,
                    UnitPrice = l.UnitPrice,
                    Uom = ing.BaseUom
                });

                if (l.Accepted > 0)
                {
                    var st = stockMap[(po.BranchId, ing.IngredientId)];
                    st.QuantityOnHand += l.Accepted;
                    st.UpdatedAt = recDate;

                    txBuffer.Add(new InventoryTransaction
                    {
                        BranchId = po.BranchId,
                        IngredientId = ing.IngredientId,
                        TransactionType = "GOODS_RECEIPT",
                        QuantityChange = l.Accepted,
                        BalanceAfter = st.QuantityOnHand,
                        ReferenceType = "GOODS_RECEIPT_QC",
                        ReferenceId = grnCode,
                        Note = $"Nhập kho QC từ đơn {po.PoCode}: Đạt {l.Accepted:N0} {ing.BaseUom}" +
                               (l.Rejected > 0 ? $", Trả lại {l.Rejected:N0} ({l.RejectReason})" : ""),
                        CreatedAt = recDate,
                        CreatedByUserId = recByUserId
                    });
                }
            }
            db.GoodsReceipts.Add(grn);
            await db.SaveChangesAsync();
        }

        // 1-3: 3 PO COMPLETED (đã nhận đủ 100%)
        var po1 = await AddPoAsync($"PO-{nowUtc.AddDays(-18):yyyyMMdd}-001", "NCC-CP01", br1, "COMPLETED",
            nowUtc.AddDays(-18), nowUtc.AddDays(-16), kho1Id, "Nhập định kỳ hạt cà phê cho BR01",
            [("ING_ROBUSTA", 15000, 15000, 185m), ("ING_ARABICA", 8000, 8000, 295m)]);
        await AddGrnAsync($"GRN-{nowUtc.AddDays(-16):yyyyMMdd}-001", po1, nowUtc.AddDays(-16), kho1Id,
            "Nguyễn Tài Xế", "INV-CN-202601", "Kiểm định QC đạt 100%, hạt thơm đúng chuẩn rang vừa",
            [("ING_ROBUSTA", 15000, 15000, 0, 0, null, 185m), ("ING_ARABICA", 8000, 8000, 0, 0, null, 295m)]);

        var po2 = await AddPoAsync($"PO-{nowUtc.AddDays(-12):yyyyMMdd}-001", "NCC-SL02", br1, "COMPLETED",
            nowUtc.AddDays(-12), nowUtc.AddDays(-11), kho1Id, "Nhập sữa tươi thanh trùng & kem béo BR01",
            [("ING_SUATUOI", 30000, 30000, 34m), ("ING_SUADAC", 12000, 12000, 74m), ("ING_KEM_BEO", 8000, 8000, 78m)]);
        await AddGrnAsync($"GRN-{nowUtc.AddDays(-11):yyyyMMdd}-001", po2, nowUtc.AddDays(-11), kho1Id,
            "Trần Giao Lạnh", "INV-DL-202611", "Xe lạnh đảm bảo 4°C, hạn sử dụng còn > 14 ngày",
            [("ING_SUATUOI", 30000, 30000, 0, 0, null, 34m), ("ING_SUADAC", 12000, 12000, 0, 0, null, 74m), ("ING_KEM_BEO", 8000, 8000, 0, 0, null, 78m)]);

        var po3 = await AddPoAsync($"PO-{nowUtc.AddDays(-9):yyyyMMdd}-001", "NCC-TR03", br2, "COMPLETED",
            nowUtc.AddDays(-9), nowUtc.AddDays(-7), kho2Id, "Nhập nguyên liệu trà & trân châu BR02",
            [("ING_TRA_DEN", 20000, 20000, 14m), ("ING_TRA_OOLONG", 20000, 20000, 19.5m), ("ING_TRANCHAU", 8000, 8000, 42m)]);
        await AddGrnAsync($"GRN-{nowUtc.AddDays(-7):yyyyMMdd}-001", po3, nowUtc.AddDays(-7), kho2Id,
            "Lê Văn Giao", "INV-BL-202607", "Đủ số lượng, bao bì nguyên vẹn",
            [("ING_TRA_DEN", 20000, 20000, 0, 0, null, 14m), ("ING_TRA_OOLONG", 20000, 20000, 0, 0, null, 19.5m), ("ING_TRANCHAU", 8000, 8000, 0, 0, null, 42m)]);

        // 4-5: 2 PO PARTIALLY_RECEIVED (có QC Cách ly & Trả lại, sẵn sàng nhận đợt 2)
        var po4 = await AddPoAsync($"PO-{nowUtc.AddDays(-5):yyyyMMdd}-001", "NCC-TR03", br1, "PARTIALLY_RECEIVED",
            nowUtc.AddDays(-5), nowUtc.AddDays(-3), kho1Id, "Đặt đào ngâm, syrup và matcha (giao làm 2 đợt)",
            [("ING_DAO_MIENG", 10000, 7000, 70m), ("ING_SYRUP_DAO", 6000, 4500, 245m), ("ING_MATCHA", 3000, 2000, 960m)]);
        await AddGrnAsync($"GRN-{nowUtc.AddDays(-3):yyyyMMdd}-001", po4, nowUtc.AddDays(-3), kho1Id,
            "Phạm Giao Hàng", "INV-BL-202619", "Đợt 1: Có 2 lon đào bị móp (trả lại) và 500g matcha chờ kiểm tra thêm",
            [("ING_DAO_MIENG", 8640, 7000, 0, 1640, "Lon bị móp méo vỏ trong lúc vận chuyển", 70m),
             ("ING_SYRUP_DAO", 4500, 4500, 0, 0, null, 245m),
             ("ING_MATCHA", 2500, 2000, 500, 0, "1 gói rách tem phụ, tạm cách ly chờ xác nhận NCC", 960m)]);

        var po5 = await AddPoAsync($"PO-{nowUtc.AddDays(-4):yyyyMMdd}-001", "NCC-BB04", br2, "PARTIALLY_RECEIVED",
            nowUtc.AddDays(-4), nowUtc.AddDays(-2), kho2Id, "Nhập bao bì ly nhựa & bánh ngọt cuối tuần BR02",
            [("ING_LY_NHUA", 1000, 600, 1100m), ("ING_CROISSANT", 80, 50, 18000m), ("ING_TIRAMISU", 60, 40, 24000m)]);
        await AddGrnAsync($"GRN-{nowUtc.AddDays(-2):yyyyMMdd}-001", po5, nowUtc.AddDays(-2), kho2Id,
            "Ngô Vận Chuyển", "INV-BB-202622", "Đợt 1 giao trước 60%, có 10 bánh bị xẹp hộp trả lại",
            [("ING_LY_NHUA", 600, 600, 0, 0, null, 1100m),
             ("ING_CROISSANT", 60, 50, 0, 10, "Bánh bị bẹp do xếp chồng hàng nặng", 18000m),
             ("ING_TIRAMISU", 40, 40, 0, 0, null, 24000m)]);

        // 6-7: 2 PO ORDERED (đang chờ giao — sẵn sàng để người đánh giá mở màn hình Kiểm định QC test trực tiếp!)
        await AddPoAsync($"PO-{nowUtc.AddDays(-1):yyyyMMdd}-001", "NCC-SL02", br1, "ORDERED",
            nowUtc.AddDays(-1), nowUtc.AddDays(1), kho1Id, "Bổ sung sữa tươi & sữa đặc chuẩn bị cuối tuần — CHỜ NHẬP QC",
            [("ING_SUATUOI", 24000, 0, 34m), ("ING_SUADAC", 9500, 0, 74m), ("ING_KEM_BEO", 6000, 0, 78m)]);

        await AddPoAsync($"PO-{nowUtc:yyyyMMdd}-001", "NCC-TR03", br3, "ORDERED",
            nowUtc.AddHours(-4), nowUtc.AddDays(1), mgr3Id, "Nhập khẩn cấp Bột Matcha & Đào miếng đang sắp hết tại BR03 — CHỜ NHẬP QC",
            [("ING_MATCHA", 2000, 0, 960m), ("ING_DAO_MIENG", 6560, 0, 70m), ("ING_TRANCHAU", 5000, 0, 42m)]);

        // 8: 1 PO DRAFT
        await AddPoAsync($"PO-{nowUtc:yyyyMMdd}-002", "NCC-CP01", br2, "DRAFT",
            nowUtc.AddHours(-2), nowUtc.AddDays(3), adminId, "Đơn dự trù nhập hạt cà phê tuần sau (Bản nháp)",
            [("ING_ROBUSTA", 10000, 0, 185m), ("ING_ARABICA", 5000, 0, 295m)]);

        // 9: 1 PO CANCELLED
        await AddPoAsync($"PO-{nowUtc.AddDays(-14):yyyyMMdd}-002", "NCC-OLD05", br1, "CANCELLED",
            nowUtc.AddDays(-14), nowUtc.AddDays(-10), adminId, "Đã hủy do NCC Minh Phát báo trễ lịch giao 5 ngày",
            [("ING_TRANCHAU", 10000, 0, 46m)]);
    }

    private static async Task SeedStockTransfersAndAdjustmentsAsync(
        CafeDbContext db,
        Branch br1, Branch br2, Branch br3,
        Dictionary<string, Ingredient> ingByCode,
        Dictionary<string, UserAccount> userByUsername,
        Dictionary<(int BranchId, int IngId), BranchInventory> stockMap,
        List<InventoryTransaction> txBuffer,
        DateTime nowUtc)
    {
        int mgr1 = userByUsername["manager1"].UserId;
        int mgr2 = userByUsername["manager2"].UserId;
        int mgr3 = userByUsername["manager3"].UserId;
        int kho1 = userByUsername["kho1"].UserId;
        int kho2 = userByUsername["kho2"].UserId;

        // 1. REQUESTED: BR03 xin BR01 (test Duyệt / Từ chối)
        db.StockTransfers.Add(new StockTransfer
        {
            TransferCode = $"TRF-{nowUtc:yyyyMMdd}-001",
            FromBranchId = br1.BranchId,
            ToBranchId = br3.BranchId,
            Status = "REQUESTED",
            RequestedDate = nowUtc.AddHours(-3),
            RequestedByUserId = mgr3,
            RequestNote = "BR03 sắp hết Bột Matcha và Sữa đặc, xin điều chuyển gấp từ BR01",
            Details =
            [
                new StockTransferDetail { IngredientId = ingByCode["ING_MATCHA"].IngredientId, RequestedQuantity = 500, ApprovedQuantity = 500, Uom = "g" },
                new StockTransferDetail { IngredientId = ingByCode["ING_SUADAC"].IngredientId, RequestedQuantity = 3000, ApprovedQuantity = 3000, Uom = "ml" }
            ]
        });

        // 2. APPROVED: BR02 xin BR01, đã duyệt chờ xuất kho (test nút Xuất kho)
        db.StockTransfers.Add(new StockTransfer
        {
            TransferCode = $"TRF-{nowUtc:yyyyMMdd}-002",
            FromBranchId = br1.BranchId,
            ToBranchId = br2.BranchId,
            Status = "APPROVED",
            RequestedDate = nowUtc.AddHours(-6),
            RequestedByUserId = kho2,
            ApprovedDate = nowUtc.AddHours(-4),
            ApprovedByUserId = mgr1,
            RequestNote = "Xin điều chuyển hạt Arabica chuẩn bị ca tối cuối tuần",
            ApprovalNote = "Đã duyệt đủ số lượng, thủ kho BR01 tiến hành xuất kho",
            Details =
            [
                new StockTransferDetail { IngredientId = ingByCode["ING_ARABICA"].IngredientId, RequestedQuantity = 2000, ApprovedQuantity = 2000, Uom = "g" },
                new StockTransferDetail { IngredientId = ingByCode["ING_SYRUP_CARAMEL"].IngredientId, RequestedQuantity = 1000, ApprovedQuantity = 750, Uom = "ml" }
            ]
        });

        // 3. IN_TRANSIT: BR01 đã xuất cho BR02, đang vận chuyển (test nút Nhận hàng & Đối soát!)
        var inTransitCode = $"TRF-{nowUtc.AddDays(-1):yyyyMMdd}-001";
        var inTransitTime = nowUtc.AddHours(-5);
        var trfInTransit = new StockTransfer
        {
            TransferCode = inTransitCode,
            FromBranchId = br1.BranchId,
            ToBranchId = br2.BranchId,
            Status = "IN_TRANSIT",
            RequestedDate = nowUtc.AddDays(-1),
            RequestedByUserId = mgr2,
            ApprovedDate = nowUtc.AddHours(-10),
            ApprovedByUserId = mgr1,
            DispatchedDate = inTransitTime,
            DispatchedByUserId = kho1,
            RequestNote = "Điều chuyển Đào miếng và Trân châu sang BR02",
            ApprovalNote = "Đã xuất kho, xe nội bộ giao trong ngày",
            Details =
            [
                new StockTransferDetail { IngredientId = ingByCode["ING_DAO_MIENG"].IngredientId, RequestedQuantity = 2000, ApprovedQuantity = 2000, DispatchedQuantity = 2000, Uom = "g" },
                new StockTransferDetail { IngredientId = ingByCode["ING_TRANCHAU"].IngredientId, RequestedQuantity = 3000, ApprovedQuantity = 3000, DispatchedQuantity = 3000, Uom = "g" }
            ]
        };
        db.StockTransfers.Add(trfInTransit);
        foreach (var d in trfInTransit.Details)
        {
            var st = stockMap[(br1.BranchId, d.IngredientId)];
            if (st.QuantityOnHand >= d.DispatchedQuantity)
            {
                st.QuantityOnHand -= d.DispatchedQuantity;
                st.UpdatedAt = inTransitTime;
                txBuffer.Add(new InventoryTransaction
                {
                    BranchId = br1.BranchId,
                    IngredientId = d.IngredientId,
                    TransactionType = "TRANSFER_OUT",
                    QuantityChange = -d.DispatchedQuantity,
                    BalanceAfter = st.QuantityOnHand,
                    ReferenceType = "TRANSFER",
                    ReferenceId = inTransitCode,
                    Note = $"Xuất điều chuyển tới {br2.BranchName}: -{d.DispatchedQuantity:N0} {d.Uom}",
                    CreatedAt = inTransitTime,
                    CreatedByUserId = kho1
                });
            }
        }

        // 4 & 5. 2 phiếu COMPLETED (nhận đủ 100%)
        var comp1Code = $"TRF-{nowUtc.AddDays(-8):yyyyMMdd}-001";
        var comp1Time = nowUtc.AddDays(-8);
        var trfComp1 = new StockTransfer
        {
            TransferCode = comp1Code,
            FromBranchId = br1.BranchId,
            ToBranchId = br3.BranchId,
            Status = "COMPLETED",
            RequestedDate = comp1Time.AddHours(-6),
            RequestedByUserId = mgr3,
            ApprovedDate = comp1Time.AddHours(-5),
            ApprovedByUserId = mgr1,
            DispatchedDate = comp1Time.AddHours(-3),
            DispatchedByUserId = kho1,
            ReceivedDate = comp1Time,
            ReceivedByUserId = mgr3,
            RequestNote = "Hỗ trợ Robusta và Ly nhựa cho chi nhánh Thủ Đức",
            ApprovalNote = "Duyệt điều chuyển nội bộ",
            ReconciliationNote = "Đã kiểm đếm nhận đủ 100% đúng chứng từ",
            Details =
            [
                new StockTransferDetail { IngredientId = ingByCode["ING_ROBUSTA"].IngredientId, RequestedQuantity = 3000, ApprovedQuantity = 3000, DispatchedQuantity = 3000, ReceivedQuantity = 3000, Uom = "g" },
                new StockTransferDetail { IngredientId = ingByCode["ING_LY_NHUA"].IngredientId, RequestedQuantity = 300, ApprovedQuantity = 300, DispatchedQuantity = 300, ReceivedQuantity = 300, Uom = "cai" }
            ]
        };
        db.StockTransfers.Add(trfComp1);

        var comp2Code = $"TRF-{nowUtc.AddDays(-6):yyyyMMdd}-001";
        var comp2Time = nowUtc.AddDays(-6);
        var trfComp2 = new StockTransfer
        {
            TransferCode = comp2Code,
            FromBranchId = br2.BranchId,
            ToBranchId = br3.BranchId,
            Status = "COMPLETED",
            RequestedDate = comp2Time.AddHours(-5),
            RequestedByUserId = mgr3,
            ApprovedDate = comp2Time.AddHours(-4),
            ApprovedByUserId = mgr2,
            DispatchedDate = comp2Time.AddHours(-2),
            DispatchedByUserId = kho2,
            ReceivedDate = comp2Time,
            ReceivedByUserId = mgr3,
            RequestNote = "Điều chuyển cốt Trà đen & Trà Oolong",
            ApprovalNote = "Đã giao đủ",
            ReconciliationNote = "Khớp 100%",
            Details =
            [
                new StockTransferDetail { IngredientId = ingByCode["ING_TRA_DEN"].IngredientId, RequestedQuantity = 4000, ApprovedQuantity = 4000, DispatchedQuantity = 4000, ReceivedQuantity = 4000, Uom = "ml" }
            ]
        };
        db.StockTransfers.Add(trfComp2);

        // 6. COMPLETED_DISCREPANCY: Có hao hụt vận chuyển + bút toán TRANSIT_LOSS
        var discCode = $"TRF-{nowUtc.AddDays(-4):yyyyMMdd}-001";
        var discTime = nowUtc.AddDays(-4);
        var suaTuoiId = ingByCode["ING_SUATUOI"].IngredientId;
        db.StockTransfers.Add(new StockTransfer
        {
            TransferCode = discCode,
            FromBranchId = br1.BranchId,
            ToBranchId = br2.BranchId,
            Status = "COMPLETED_DISCREPANCY",
            RequestedDate = discTime.AddHours(-6),
            RequestedByUserId = kho2,
            ApprovedDate = discTime.AddHours(-5),
            ApprovedByUserId = mgr1,
            DispatchedDate = discTime.AddHours(-3),
            DispatchedByUserId = kho1,
            ReceivedDate = discTime,
            ReceivedByUserId = kho2,
            RequestNote = "Điều chuyển gấp Sữa tươi sang BR02",
            ApprovalNote = "Xuất 6 hộp (6000ml)",
            ReconciliationNote = "Thực nhận 5 hộp (5000ml), vỡ 1 hộp 1000ml trong thùng đá khi vận chuyển",
            Details =
            [
                new StockTransferDetail
                {
                    IngredientId = suaTuoiId,
                    RequestedQuantity = 6000,
                    ApprovedQuantity = 6000,
                    DispatchedQuantity = 6000,
                    ReceivedQuantity = 5000,
                    DiscrepancyQuantity = -1000,
                    DiscrepancyReason = "Vỡ 1 hộp sữa 1L trong quá trình vận chuyển",
                    Uom = "ml"
                }
            ]
        });

        var stBr2Milk = stockMap[(br2.BranchId, suaTuoiId)];
        txBuffer.Add(new InventoryTransaction
        {
            BranchId = br2.BranchId,
            IngredientId = suaTuoiId,
            TransactionType = "TRANSFER_IN",
            QuantityChange = 5000,
            BalanceAfter = stBr2Milk.QuantityOnHand,
            ReferenceType = "TRANSFER",
            ReferenceId = discCode,
            Note = $"Nhận điều chuyển từ {br1.BranchName}: +5,000 ml",
            CreatedAt = discTime,
            CreatedByUserId = kho2
        });
        txBuffer.Add(new InventoryTransaction
        {
            BranchId = br2.BranchId,
            IngredientId = suaTuoiId,
            TransactionType = "TRANSIT_LOSS",
            QuantityChange = -1000,
            BalanceAfter = stBr2Milk.QuantityOnHand,
            ReferenceType = "TRANSFER_LOSS",
            ReferenceId = discCode,
            Note = "[Hao hụt vận chuyển] Vỡ 1 hộp sữa 1L trong quá trình vận chuyển: -1,000 ml",
            CreatedAt = discTime.AddSeconds(1),
            CreatedByUserId = kho2
        });

        // 7. REJECTED & CANCELLED
        db.StockTransfers.Add(new StockTransfer
        {
            TransferCode = $"TRF-{nowUtc.AddDays(-10):yyyyMMdd}-001",
            FromBranchId = br3.BranchId,
            ToBranchId = br2.BranchId,
            Status = "REJECTED",
            RequestedDate = nowUtc.AddDays(-10),
            RequestedByUserId = kho2,
            ApprovedDate = nowUtc.AddDays(-10).AddHours(2),
            ApprovedByUserId = mgr3,
            RequestNote = "Xin điều chuyển bánh Tiramisu từ BR03",
            ApprovalNote = "Từ chối do BR03 cũng đang cận ngưỡng tồn kho bánh Tiramisu",
            Details =
            [
                new StockTransferDetail { IngredientId = ingByCode["ING_TIRAMISU"].IngredientId, RequestedQuantity = 10, ApprovedQuantity = 0, Uom = "cai" }
            ]
        });

        db.StockTransfers.Add(new StockTransfer
        {
            TransferCode = $"TRF-{nowUtc.AddDays(-11):yyyyMMdd}-001",
            FromBranchId = br1.BranchId,
            ToBranchId = br2.BranchId,
            Status = "CANCELLED",
            RequestedDate = nowUtc.AddDays(-11),
            RequestedByUserId = kho2,
            RequestNote = "Xin bổ sung đường nước",
            ReconciliationNote = "[ĐÃ HỦY] Nhà cung cấp đã giao trực tiếp tới BR02",
            Details =
            [
                new StockTransferDetail { IngredientId = ingByCode["ING_DUONG_NUOC"].IngredientId, RequestedQuantity = 4000, ApprovedQuantity = 4000, Uom = "ml" }
            ]
        });

        await db.SaveChangesAsync();

        // Điều chỉnh kiểm kê chủ đích để kích hoạt đầy đủ cảnh báo "Sắp hết hàng" & "Hết hàng" ở mỗi chi nhánh
        var targetedStockLevels = new (Branch Branch, string IngCode, decimal TargetQty, string Reason, int UserId)[]
        {
            // BR01: 3 nguyên liệu dưới ngưỡng cảnh báo (MinStockAlert)
            (br1, "ING_DAO_MIENG",  620m,  "Kiểm kê cuối ngày — tiêu hao cao giờ trưa", kho1),
            (br1, "ING_MATCHA",     280m,  "Kiểm kê định kỳ — sắp dưới ngưỡng an toàn", kho1),
            (br1, "ING_TIRAMISU",     8m,  "Hao hụt trưng bày tủ bánh",                kho1),
            // BR02: 3 nguyên liệu dưới ngưỡng cảnh báo
            (br2, "ING_TRANCHAU",   850m,  "Kiểm kê cuối ca tối — hủy mẻ trân châu quá 4 tiếng", kho2),
            (br2, "ING_SUADAC",    1450m,  "Kiểm kê cuối ngày — cần nhập bổ sung",               kho2),
            (br2, "ING_CROISSANT",    9m,  "Hao hụt bánh cuối ngày",                             kho2),
            // BR03: 1 nguyên liệu HẾT HÀNG (0) + 3 nguyên liệu dưới ngưỡng cảnh báo
            (br3, "ING_MATCHA",       0m,  "Hết hàng hoàn toàn — đã tạo PO & phiếu xin điều chuyển", mgr3),
            (br3, "ING_SUADAC",    1200m,  "Cận ngưỡng cảnh báo — chờ duyệt phiếu TRF",              mgr3),
            (br3, "ING_DAO_MIENG",  540m,  "Kiểm kê định kỳ — sắp hết đào ngâm",                     mgr3),
            (br3, "ING_LY_NHUA",    140m,  "Kiểm kê bao bì cuối tuần",                               mgr3)
        };

        var auditTime = nowUtc.AddHours(-2);
        foreach (var t in targetedStockLevels)
        {
            var ing = ingByCode[t.IngCode];
            var st = stockMap[(t.Branch.BranchId, ing.IngredientId)];
            decimal oldQty = st.QuantityOnHand;
            decimal diff = t.TargetQty - oldQty;
            st.QuantityOnHand = t.TargetQty;
            st.UpdatedAt = auditTime;

            txBuffer.Add(new InventoryTransaction
            {
                BranchId = t.Branch.BranchId,
                IngredientId = ing.IngredientId,
                TransactionType = "STOCK_ADJUSTMENT",
                QuantityChange = diff,
                BalanceAfter = t.TargetQty,
                ReferenceType = "ADJUSTMENT",
                ReferenceId = $"KK{auditTime.AddHours(7):yyMMdd}-{t.Branch.BranchCode}",
                Note = $"[Kiểm kê] {t.Reason} | Cũ: {oldQty:N1}{ing.BaseUom} -> Mới: {t.TargetQty:N1}{ing.BaseUom}",
                CreatedAt = auditTime,
                CreatedByUserId = t.UserId
            });
        }
    }

    private static async Task EnsureExtendedTablesAsync(CafeDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync(@"
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'OrderRefunds')
            BEGIN
                CREATE TABLE dbo.OrderRefunds (
                    RefundId BIGINT IDENTITY(1,1) PRIMARY KEY,
                    OrderId BIGINT NOT NULL,
                    PaymentId BIGINT NULL,
                    RefundAmount DECIMAL(18,2) NOT NULL,
                    RefundMethod VARCHAR(20) NOT NULL DEFAULT 'CASH',
                    RefundReason NVARCHAR(255) NOT NULL,
                    Status VARCHAR(20) NOT NULL DEFAULT 'COMPLETED',
                    ProcessedByUserId INT NOT NULL DEFAULT 1,
                    ProcessedByName NVARCHAR(100) NOT NULL DEFAULT '',
                    RefundedAt DATETIME NOT NULL DEFAULT GETUTCDATE(),
                    CONSTRAINT FK_OrderRefunds_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders(OrderId) ON DELETE CASCADE
                );
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ToppingRecipeDetails')
            BEGIN
                CREATE TABLE dbo.ToppingRecipeDetails (
                    ToppingRecipeDetailId INT IDENTITY(1,1) PRIMARY KEY,
                    ToppingId INT NOT NULL,
                    IngredientId INT NOT NULL,
                    Quantity DECIMAL(12,3) NOT NULL,
                    Uom NVARCHAR(20) NOT NULL DEFAULT 'g',
                    CONSTRAINT FK_TRD_Toppings FOREIGN KEY (ToppingId) REFERENCES dbo.Toppings(ToppingId) ON DELETE CASCADE,
                    CONSTRAINT FK_TRD_Ingredients FOREIGN KEY (IngredientId) REFERENCES dbo.Ingredients(IngredientId)
                );
            END
        ");
    }

    private static async Task ClearAllDataAsync(CafeDbContext db)
    {
        // Xóa theo đúng thứ tự ngược khóa ngoại (bao gồm cả các bảng mở rộng/legacy nếu tồn tại)
        await db.Database.ExecuteSqlRawAsync(@"
            IF OBJECT_ID('dbo.GoodsReceiptDetails', 'U') IS NOT NULL DELETE FROM dbo.GoodsReceiptDetails;
            IF OBJECT_ID('dbo.GoodsReceipts', 'U') IS NOT NULL DELETE FROM dbo.GoodsReceipts;
            IF OBJECT_ID('dbo.PurchaseOrderDetails', 'U') IS NOT NULL DELETE FROM dbo.PurchaseOrderDetails;
            IF OBJECT_ID('dbo.PurchaseOrders', 'U') IS NOT NULL DELETE FROM dbo.PurchaseOrders;
            IF OBJECT_ID('dbo.SupplierIngredients', 'U') IS NOT NULL DELETE FROM dbo.SupplierIngredients;
            IF OBJECT_ID('dbo.Suppliers', 'U') IS NOT NULL DELETE FROM dbo.Suppliers;

            IF OBJECT_ID('dbo.StockTransferDetails', 'U') IS NOT NULL DELETE FROM dbo.StockTransferDetails;
            IF OBJECT_ID('dbo.StockTransfers', 'U') IS NOT NULL DELETE FROM dbo.StockTransfers;
            IF OBJECT_ID('dbo.InventoryTransactions', 'U') IS NOT NULL DELETE FROM dbo.InventoryTransactions;

            IF OBJECT_ID('dbo.OrderItemToppings', 'U') IS NOT NULL DELETE FROM dbo.OrderItemToppings;
            IF OBJECT_ID('dbo.OrderItems', 'U') IS NOT NULL DELETE FROM dbo.OrderItems;
            IF OBJECT_ID('dbo.OrderReceipts', 'U') IS NOT NULL DELETE FROM dbo.OrderReceipts;
            IF OBJECT_ID('dbo.OrderRefunds', 'U') IS NOT NULL DELETE FROM dbo.OrderRefunds;
            IF OBJECT_ID('dbo.Refunds', 'U') IS NOT NULL DELETE FROM dbo.Refunds;
            IF OBJECT_ID('dbo.Payments', 'U') IS NOT NULL DELETE FROM dbo.Payments;
            IF OBJECT_ID('dbo.Orders', 'U') IS NOT NULL DELETE FROM dbo.Orders;
            IF OBJECT_ID('dbo.WorkShifts', 'U') IS NOT NULL DELETE FROM dbo.WorkShifts;

            IF OBJECT_ID('dbo.RecipeDetails', 'U') IS NOT NULL DELETE FROM dbo.RecipeDetails;
            IF OBJECT_ID('dbo.RecipeVersions', 'U') IS NOT NULL DELETE FROM dbo.RecipeVersions;
            IF OBJECT_ID('dbo.Recipes', 'U') IS NOT NULL DELETE FROM dbo.Recipes;
            IF OBJECT_ID('dbo.ToppingRecipeDetails', 'U') IS NOT NULL DELETE FROM dbo.ToppingRecipeDetails;
            IF OBJECT_ID('dbo.Toppings', 'U') IS NOT NULL DELETE FROM dbo.Toppings;
            IF OBJECT_ID('dbo.BranchInventory', 'U') IS NOT NULL DELETE FROM dbo.BranchInventory;
            IF OBJECT_ID('dbo.BranchProductPrices', 'U') IS NOT NULL DELETE FROM dbo.BranchProductPrices;
            IF OBJECT_ID('dbo.ProductVariants', 'U') IS NOT NULL DELETE FROM dbo.ProductVariants;
            IF OBJECT_ID('dbo.Products', 'U') IS NOT NULL DELETE FROM dbo.Products;
            IF OBJECT_ID('dbo.ProductCategories', 'U') IS NOT NULL DELETE FROM dbo.ProductCategories;
            IF OBJECT_ID('dbo.Ingredients', 'U') IS NOT NULL DELETE FROM dbo.Ingredients;

            IF OBJECT_ID('dbo.Promotions', 'U') IS NOT NULL DELETE FROM dbo.Promotions;
            IF OBJECT_ID('dbo.Customers', 'U') IS NOT NULL DELETE FROM dbo.Customers;

            IF OBJECT_ID('dbo.UserRoleBranchAssignments', 'U') IS NOT NULL DELETE FROM dbo.UserRoleBranchAssignments;
            IF OBJECT_ID('dbo.UserAccounts', 'U') IS NOT NULL DELETE FROM dbo.UserAccounts;
            IF OBJECT_ID('dbo.Employees', 'U') IS NOT NULL DELETE FROM dbo.Employees;
            IF OBJECT_ID('dbo.RolePermissions', 'U') IS NOT NULL DELETE FROM dbo.RolePermissions;
            IF OBJECT_ID('dbo.Roles', 'U') IS NOT NULL DELETE FROM dbo.Roles;
            IF OBJECT_ID('dbo.Branches', 'U') IS NOT NULL DELETE FROM dbo.Branches;

            -- Reset IDENTITY về 0 chỉ với các bảng đã từng phát sinh ID để bản ghi mới bắt đầu từ ID = 1
            DECLARE @sql NVARCHAR(MAX) = N'';
            SELECT @sql += N'DBCC CHECKIDENT (''' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N''', RESEED, 0);'
            FROM sys.tables t
            JOIN sys.schemas s ON t.schema_id = s.schema_id
            WHERE EXISTS (
                SELECT 1 FROM sys.identity_columns ic
                WHERE ic.object_id = t.object_id AND ic.last_value IS NOT NULL
            );
            EXEC sp_executesql @sql;
        ");
    }
}
