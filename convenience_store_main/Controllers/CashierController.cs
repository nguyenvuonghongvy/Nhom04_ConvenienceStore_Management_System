using convenience_store_main.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security;

namespace convenience_store.Controllers
{
    [Authorize]
    public class CashierController : Controller
    {
        // 1. Cấu hình kết nối
        private static string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;

        // 2. Khởi tạo DB Context dùng chung cho các báo cáo (LINQ)
        private DatabaseDataContextDataContext db = new DatabaseDataContextDataContext(_conn);

        // 3. Đóng kết nối khi xong request
        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }

        // Helper: Kiểm tra quyền
        private bool HasPermission(string permissionCode)
        {
            string username = Session["Username"]?.ToString();
            if (string.IsNullOrEmpty(username) && User.Identity.IsAuthenticated) username = User.Identity.Name;
            if (string.IsNullOrEmpty(username)) return false;
            return db.group_permissions.Any(gp => gp.username == username && gp.permission.code_pers == permissionCode);
        }

        // Filter: Chặn nếu không phải Cashier
        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            string action = filterContext.ActionDescriptor.ActionName;
            if (action == "Login" || action == "AccessDenied") { base.OnActionExecuting(filterContext); return; }
            var role = Session["Role"]?.ToString();
            if (role != "Cashier") { filterContext.Result = RedirectToAction("AccessDenied", "Cashier"); return; }
            base.OnActionExecuting(filterContext);
        }

        [AllowAnonymous] public ActionResult AccessDenied() { return View(); }

        // ==========================================
        // 1. LOGIN (SỬ DỤNG ADO.NET)
        // ==========================================
        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            if (User.Identity.IsAuthenticated && Session["Role"]?.ToString() == "Cashier") return RedirectToAction("Dashboard");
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
                            if (!roleRaw.Contains("cashier"))
                            {
                                ModelState.AddModelError("", "Tài khoản không phải Thu ngân.");
                                return View();
                            }

                            FormsAuthentication.SetAuthCookie(username, rememberMe);
                            Session["AccountId"] = Convert.ToInt64(reader["id"]);
                            Session["Username"] = username;
                            Session["Role"] = "Cashier";

                            // Lấy thông tin nhân viên để hiển thị Dashboard
                            var accInfo = db.accounts.SingleOrDefault(a => a.username == username);
                            if (accInfo?.employee != null)
                            {
                                Session["EmployeeName"] = accInfo.employee.full_name;
                                Session["EmployeeCode"] = accInfo.employee.code_employee;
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

        // ==========================================
        // 2. DASHBOARD (HIỂN THỊ THÔNG TIN NHÂN VIÊN)
        // ==========================================
        public ActionResult Dashboard()
        {
            // Lấy thông tin từ Session để hiển thị
            ViewBag.EmployeeName = Session["EmployeeName"];
            ViewBag.EmployeeCode = Session["EmployeeCode"];
            return View();
        }

        // ==========================================
        // 3. CÁC BÁO CÁO (SỬ DỤNG LINQ)
        // ==========================================

        // --- BÁO CÁO NGÀY ---
        public ActionResult ReportSalesDay(DateTime? date = null)
        {
            if (!HasPermission("REPORT_SALES_DAY")) return RedirectToAction("AccessDenied");

            var selectedDate = date ?? DateTime.Today;
            ViewBag.SelectedDate = selectedDate;

            var query = db.sales_orders
                          .Where(o => o.sold_at >= selectedDate && o.sold_at < selectedDate.AddDays(1))
                          .GroupBy(o => 1)
                          .Select(g => new ReportViewModel
                          {
                              Label = selectedDate.ToString("dd/MM/yyyy"),
                              TotalOrders = g.Count(),
                              TotalRevenue = g.Sum(x => x.total)
                          }).ToList();

            return View(query);
        }

        // --- BÁO CÁO THÁNG ---
        public ActionResult ReportSalesMonth(int? year = null, int? month = null)
        {
            if (!HasPermission("REPORT_SALES_MONTH")) return RedirectToAction("AccessDenied");

            int y = year ?? DateTime.Now.Year;
            int m = month ?? DateTime.Now.Month;
            ViewBag.SelectedYear = y;
            ViewBag.SelectedMonth = m;

            // Kéo dữ liệu về RAM trước khi GroupBy Date để tránh lỗi SQL translation với DateTime
            var data = db.sales_orders
                         .Where(o => o.sold_at.Value.Year == y && o.sold_at.Value.Month == m)
                         .ToList();

            var query = data.GroupBy(o => o.sold_at.Value.Date)
                            .Select(g => new ReportViewModel
                            {
                                Label = g.Key.ToString("dd/MM/yyyy"),
                                TotalOrders = g.Count(),
                                TotalRevenue = g.Sum(x => x.total)
                            })
                            .OrderBy(x => x.Label)
                            .ToList();

            return View(query);
        }

        // --- TOP SẢN PHẨM ---
        public ActionResult ReportTopProduct(int? top = 10, DateTime? fromDate = null, DateTime? toDate = null)
        {
            if (!HasPermission("REPORT_TOP_PRODUCT")) return RedirectToAction("AccessDenied");

            var start = fromDate ?? DateTime.Today.AddDays(-30);
            var end = toDate ?? DateTime.Today;
            ViewBag.Top = top; ViewBag.FromDate = start; ViewBag.ToDate = end;

            var query = (from d in db.sales_order_items
                         join o in db.sales_orders on d.id_order equals o.id
                         where o.sold_at >= start && o.sold_at < end.AddDays(1)
                         group d by d.product.tag into g
                         select new ReportProductViewModel
                         {
                             ProductName = g.Key,
                             Quantity = g.Sum(x => x.quantity),
                             Revenue = g.Sum(x => x.line_total)
                         })
                         .OrderByDescending(x => x.Quantity)
                         .Take(top ?? 10)
                         .ToList();

            return View(query);
        }

        // --- BÁO CÁO TỒN KHO (CÓ TÌM KIẾM) ---
        public ActionResult ReportStock(string search = "")
        {
            if (!HasPermission("REPORT_STOCK")) return RedirectToAction("AccessDenied");

            var query = from p in db.products
                        join i in db.inventories on p.id equals i.id_products into invs
                        from inv in invs.DefaultIfEmpty()
                        group inv by new { p.id, p.tag, p.sku } into g
                        select new ReportStockViewModel
                        {
                            Id = g.Key.id,
                            Name = g.Key.tag,
                            Sku = g.Key.sku,
                            Quantity = g.Sum(x => x != null ? x.quantity : 0)
                        };

            // Xử lý tìm kiếm
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(x => x.Sku.Contains(search) || x.Name.Contains(search));
            }
            ViewBag.SearchTerm = search;

            return View(query.ToList());
        }
    }

    // --- VIEW MODELS (Cần thiết để View hoạt động) ---
    public class ReportViewModel
    {
        public string Label { get; set; }
        public int TotalOrders { get; set; }
        public decimal TotalRevenue { get; set; }
    }

    public class ReportProductViewModel
    {
        public string ProductName { get; set; }
        public int Quantity { get; set; }
        public decimal Revenue { get; set; }
    }

    public class ReportStockViewModel
    {
        public long Id { get; set; }
        public string Name { get; set; }
        public string Sku { get; set; }
        public int Quantity { get; set; }
    }
}