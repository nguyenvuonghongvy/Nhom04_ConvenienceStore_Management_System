using convenience_store_main.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.Linq; // Cần cho DataLoadOptions
using System.Data.SqlClient;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security;

namespace convenience_store.Controllers
{
    [Authorize]
    public class ManagerController : Controller
    {
        // 1. Cấu hình kết nối (Dùng chung)
        private static string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;

        // 2. Khởi tạo DB Context dùng chung cho các chức năng quản lý (LINQ)
        private DatabaseDataContextDataContext db = new DatabaseDataContextDataContext(_conn);

        // 3. Đóng kết nối khi xong request
        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }

        // Helper: Kiểm tra quyền (Manager có full quyền trừ System)
        private bool HasPermission(string permissionCode)
        {
            string username = Session["Username"]?.ToString();
            if (string.IsNullOrEmpty(username) && User.Identity.IsAuthenticated) username = User.Identity.Name;
            if (string.IsNullOrEmpty(username)) return false;

            // Chặn các quyền hệ thống (Admin only)
            if (permissionCode.StartsWith("SYSTEM_")) return false;

            return true;
        }

        // Filter: Chặn nếu không phải Manager
        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            string action = filterContext.ActionDescriptor.ActionName;
            if (action == "Login" || action == "AccessDenied") { base.OnActionExecuting(filterContext); return; }

            var role = Session["Role"]?.ToString();
            if (role != "Manager") { filterContext.Result = RedirectToAction("AccessDenied", "Manager"); return; }

            base.OnActionExecuting(filterContext);
        }

        [AllowAnonymous] public ActionResult AccessDenied() { return View(); }

        // ==========================================
        // 1. LOGIN & DASHBOARD (SỬ DỤNG ADO.NET)
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            if (User.Identity.IsAuthenticated && Session["Role"]?.ToString() == "Manager") return RedirectToAction("Dashboard");
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public ActionResult Login(string username, string password, bool rememberMe = false, string returnUrl = null)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ModelState.AddModelError("", "Vui lòng nhập đầy đủ thông tin.");
                return View();
            }

            try
            {
                // Dùng SQL Connection trực tiếp để tránh lỗi LINQ khi đăng nhập
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_login", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@username", username);
                    cmd.Parameters.AddWithValue("@password", password);
                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            var roleRaw = reader["roles"] == DBNull.Value ? "" : reader["roles"].ToString().ToLower();
                            if (!roleRaw.Contains("manager"))
                            {
                                ModelState.AddModelError("", "Tài khoản không có quyền truy cập quản lý.");
                                return View();
                            }

                            FormsAuthentication.SetAuthCookie(username, rememberMe);
                            Session["AccountId"] = Convert.ToInt64(reader["id"]);
                            Session["Username"] = username;
                            Session["Role"] = "Manager";

                            var accInfo = db.accounts.SingleOrDefault(a => a.username == username);
                            if (accInfo?.employee != null)
                            {
                                Session["EmployeeName"] = accInfo.employee.full_name;
                            }

                            return RedirectToAction("Dashboard");
                        }
                    }
                }
                ModelState.AddModelError("", "Sai thông tin đăng nhập.");
                return View();
            }
            catch (Exception ex) { ModelState.AddModelError("", "Lỗi: " + ex.Message); return View(); }
        }

        public ActionResult Logout() { FormsAuthentication.SignOut(); Session.Clear(); return RedirectToAction("Login"); }

        public ActionResult Dashboard()
        {
            try
            {
                // Dùng ADO.NET để lấy số liệu thống kê nhanh
                using (var conn = new SqlConnection(_conn))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM products", conn)) ViewBag.ProductCount = (int)cmd.ExecuteScalar();
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM customers", conn)) ViewBag.CustomerCount = (int)cmd.ExecuteScalar();
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM sales_orders", conn)) ViewBag.OrderCount = (int)cmd.ExecuteScalar();
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM employees", conn)) ViewBag.EmployeeCount = (int)cmd.ExecuteScalar();

                    string sqlRev = "SELECT ISNULL(SUM(total), 0) FROM sales_orders WHERE MONTH(sold_at) = MONTH(GETDATE()) AND YEAR(sold_at) = YEAR(GETDATE())";
                    using (var cmd = new SqlCommand(sqlRev, conn)) ViewBag.MonthlyRevenue = Convert.ToDecimal(cmd.ExecuteScalar());
                }
            }
            catch { }
            return View();
        }

        // ==========================================
        // 2. QUẢN LÝ NHÂN VIÊN (CÓ TÌM KIẾM)
        // ==========================================

        public ActionResult EmployeeList(string search = "")
        {
            var query = db.employees.AsQueryable();
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(e => e.code_employee.Contains(search) || e.full_name.Contains(search) || e.phone.Contains(search) || e.email.Contains(search));
            }
            ViewBag.SearchTerm = search;
            return View(query.OrderByDescending(e => e.id).ToList());
        }

        [HttpGet]
        public ActionResult EmployeeCreate()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult EmployeeCreate(employee model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    model.created_at = DateTime.Now;
                    model.actived = true;
                    if (string.IsNullOrEmpty(model.code_employee))
                        model.code_employee = "EMP" + DateTime.Now.Ticks.ToString().Substring(10);

                    db.employees.InsertOnSubmit(model);
                    db.SubmitChanges();
                    return RedirectToAction("EmployeeList");
                }
                catch (Exception ex) { ModelState.AddModelError("", "Lỗi: " + ex.Message); }
            }
            return View(model);
        }

        [HttpGet]
        public ActionResult EmployeeEdit(long id)
        {
            var emp = db.employees.SingleOrDefault(e => e.id == id);
            if (emp == null) return HttpNotFound();
            return View(emp);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult EmployeeEdit(employee model)
        {
            var target = db.employees.SingleOrDefault(e => e.id == model.id);
            if (target != null)
            {
                target.full_name = model.full_name;
                target.phone = model.phone;
                target.email = model.email;
                target.salary = model.salary;
                target.actived = model.actived;
                target.updated_at = DateTime.Now;
                db.SubmitChanges();
                return RedirectToAction("EmployeeList");
            }
            return View(model);
        }

        public ActionResult EmployeeDelete(long id)
        {
            try
            {
                var emp = db.employees.SingleOrDefault(e => e.id == id);
                if (emp != null)
                {
                    db.employees.DeleteOnSubmit(emp);
                    db.SubmitChanges();
                }
            }
            catch { }
            return RedirectToAction("EmployeeList");
        }

        public ActionResult EmployeeDetail(long id)
        {
            var emp = db.employees.SingleOrDefault(e => e.id == id);
            if (emp == null) return HttpNotFound();
            return View(emp);
        }

        // ==========================================
        // 3. QUẢN LÝ KHÁCH HÀNG (CÓ TÌM KIẾM)
        // ==========================================

        public ActionResult CustomerList(string search = "")
        {
            var query = db.customers.AsQueryable();
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(c => c.code_customers.Contains(search) || c.full_name.Contains(search) || c.phone.Contains(search) || c.email.Contains(search));
            }
            ViewBag.SearchTerm = search;
            return View(query.OrderByDescending(c => c.created_at).ToList());
        }

        [HttpGet] public ActionResult CustomerCreate() { return View(); }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CustomerCreate(customer model)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    model.created_at = DateTime.Now;
                    model.actived = true;
                    model.loyalty_points = 0;
                    if (string.IsNullOrEmpty(model.code_customers)) model.code_customers = "CUS" + DateTime.Now.Ticks.ToString().Substring(12);
                    db.customers.InsertOnSubmit(model);
                    db.SubmitChanges();
                    return RedirectToAction("CustomerList");
                }
                catch { }
            }
            return View(model);
        }

        [HttpGet] public ActionResult CustomerEdit(long id) { return View(db.customers.SingleOrDefault(c => c.id == id)); }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CustomerEdit(customer model)
        {
            var t = db.customers.SingleOrDefault(x => x.id == model.id);
            if (t != null)
            {
                t.full_name = model.full_name;
                t.phone = model.phone;
                t.email = model.email;
                t.address = model.address;
                t.loyalty_points = model.loyalty_points;
                db.SubmitChanges();
                return RedirectToAction("CustomerList");
            }
            return View(model);
        }

        public ActionResult CustomerDelete(long id) { try { var c = db.customers.SingleOrDefault(x => x.id == id); db.customers.DeleteOnSubmit(c); db.SubmitChanges(); } catch { } return RedirectToAction("CustomerList"); }

        public ActionResult CustomerDetail(long id)
        {
            var cust = db.customers.SingleOrDefault(c => c.id == id);
            if (cust == null) return HttpNotFound();
            return View(cust);
        }

        // ==========================================
        // 4. QUẢN LÝ SẢN PHẨM (CÓ TÌM KIẾM)
        // ==========================================

        public ActionResult ProductList(string search = "")
        {
            var query = db.products.AsQueryable();
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(p => p.tag.Contains(search) || p.code_product.Contains(search));
            }
            ViewBag.SearchTerm = search;
            return View(query.OrderBy(p => p.tag).ToList());
        }

        [HttpGet]
        public ActionResult ProductCreate()
        {
            ViewBag.Categories = new SelectList(db.categories, "id", "tag");
            ViewBag.Units = new SelectList(db.units, "id", "tag");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ProductCreate(product model)
        {
            if (ModelState.IsValid)
            {
                model.created_at = DateTime.Now;
                model.actived = true;
                db.products.InsertOnSubmit(model);
                db.SubmitChanges();
                return RedirectToAction("ProductList");
            }
            ViewBag.Categories = new SelectList(db.categories, "id", "tag");
            ViewBag.Units = new SelectList(db.units, "id", "tag");
            return View(model);
        }

        [HttpGet] public ActionResult ProductEdit(long id) { return View(db.products.SingleOrDefault(x => x.id == id)); }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult ProductEdit(product model)
        {
            var p = db.products.SingleOrDefault(x => x.id == model.id);
            if (p != null)
            {
                p.tag = model.tag;
                p.sale_price = model.sale_price;
                p.cost_price = model.cost_price;
                p.descriptions = model.descriptions;
                db.SubmitChanges();
                return RedirectToAction("ProductList");
            }
            return View(model);
        }

        public ActionResult ProductDelete(long id) { try { var p = db.products.SingleOrDefault(x => x.id == id); db.products.DeleteOnSubmit(p); db.SubmitChanges(); } catch { } return RedirectToAction("ProductList"); }

        // [FIX] ProductDetail: Tính tồn kho tại đây để tránh lỗi EntitySet
        public ActionResult ProductDetail(long id)
        {
            var prod = db.products.SingleOrDefault(p => p.id == id);
            if (prod == null) return HttpNotFound();

            // Tính toán tồn kho và gán vào ViewBag
            int currentStock = 0;
            if (prod.inventories != null && prod.inventories.Any())
            {
                currentStock = prod.inventories.Sum(x => x.quantity);
            }
            ViewBag.CurrentStock = currentStock;

            return View(prod);
        }

        // ==========================================
        // 5. QUẢN LÝ ĐƠN HÀNG (CÓ TÌM KIẾM)
        // ==========================================

        public ActionResult OrderList(string search = "")
        {
            var query = db.sales_orders.AsQueryable();
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(o => o.code_sales_orders.Contains(search) ||
                                         (o.customer != null && o.customer.full_name.Contains(search)) ||
                                         (o.employee != null && o.employee.full_name.Contains(search)));
            }
            ViewBag.SearchTerm = search;
            return View(query.OrderByDescending(o => o.sold_at).ToList());
        }

        // [QUAN TRỌNG] OrderDetail: KHÔNG DÙNG VIEWMODEL, DÙNG VIEWBAG
        public ActionResult OrderDetail(long id)
        {
            // Eager loading
            var dlo = new DataLoadOptions();
            dlo.LoadWith<sales_order>(o => o.sales_order_items);
            dlo.LoadWith<sales_order_item>(i => i.product);
            dlo.LoadWith<sales_order>(o => o.customer);
            dlo.LoadWith<sales_order>(o => o.employee);
            db.LoadOptions = dlo;

            var order = db.sales_orders.SingleOrDefault(o => o.id == id);
            if (order == null) return HttpNotFound();

            // Truyền danh sách Items qua ViewBag
            ViewBag.OrderItems = order.sales_order_items.ToList();

            return View(order);
        }

        // ==========================================
        // 6. QUẢN LÝ TỒN KHO (CÓ TÌM KIẾM)
        // ==========================================
        public ActionResult StockList(string search = "")
        {
            var query = from p in db.products
                        join i in db.inventories on p.id equals i.id_products into invs
                        from inv in invs.DefaultIfEmpty()
                        group inv by new { p.id, p.tag, p.sku } into g
                        select new StockViewModel
                        {
                            Code = g.Key.sku,
                            Name = g.Key.tag,
                            Quantity = g.Sum(x => x != null ? x.quantity : 0)
                        };

            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(x => x.Code.Contains(search) || x.Name.Contains(search));
            }
            ViewBag.SearchTerm = search;
            return View(query.ToList());
        }

        [HttpGet]
        public ActionResult StockImport()
        {
            ViewBag.Products = db.products.Where(p => p.actived == true).ToList();
            ViewBag.Stores = db.stores.ToList();
            return View();
        }
    }

    // Chỉ giữ lại ViewModel cho Tồn kho
    public class StockViewModel { public string Code { get; set; } public string Name { get; set; } public int Quantity { get; set; } }
}