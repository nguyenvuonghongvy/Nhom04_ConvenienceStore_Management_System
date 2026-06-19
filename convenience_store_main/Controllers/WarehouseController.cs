using convenience_store_main.Models;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.Linq; // Quan trọng: Cần cho DataLoadOptions
using System.Data.SqlClient;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security;

namespace convenience_store.Controllers
{
    [Authorize]
    public class WarehouseController : Controller
    {
        // 1. Cấu hình kết nối
        private static string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;
        private DatabaseDataContextDataContext db = new DatabaseDataContextDataContext(_conn);

        // 2. Đóng kết nối
        protected override void Dispose(bool disposing) { if (disposing) db.Dispose(); base.Dispose(disposing); }

        // Helper: Check quyền
        private bool HasPermission(string permissionCode)
        {
            string username = Session["Username"]?.ToString();
            if (string.IsNullOrEmpty(username) && User.Identity.IsAuthenticated) username = User.Identity.Name;
            if (string.IsNullOrEmpty(username)) return false;
            return db.group_permissions.Any(gp => gp.username == username && gp.permission.code_pers == permissionCode);
        }

        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            string action = filterContext.ActionDescriptor.ActionName;
            if (action == "Login" || action == "AccessDenied") { base.OnActionExecuting(filterContext); return; }
            var role = Session["Role"]?.ToString();
            if (role != "Warehouse") { filterContext.Result = RedirectToAction("AccessDenied", "Warehouse"); return; }
            base.OnActionExecuting(filterContext);
        }

        [AllowAnonymous] public ActionResult AccessDenied() { return View(); }

        // --- LOGIN & DASHBOARD (ADO.NET) ---
        [HttpGet][AllowAnonymous] public ActionResult Login(string returnUrl) { if (User.Identity.IsAuthenticated && Session["Role"]?.ToString() == "Warehouse") return RedirectToAction("Dashboard"); ViewBag.ReturnUrl = returnUrl; return View(); }
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public ActionResult Login(string username, string password, bool rememberMe = false, string returnUrl = null)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)) { ModelState.AddModelError("", "Nhập đủ thông tin."); return View(); }
            try
            {
                using (var conn = new SqlConnection(_conn)) using (var cmd = new SqlCommand("sp_login", conn))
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
                            if (!roleRaw.Contains("warehouse")) { ModelState.AddModelError("", "Không phải Thủ kho."); return View(); }
                            FormsAuthentication.SetAuthCookie(username, rememberMe);
                            Session["AccountId"] = Convert.ToInt64(reader["id"]);
                            Session["Username"] = username;
                            Session["Role"] = "Warehouse";
                            return RedirectToAction("Dashboard");
                        }
                    }
                }
                ModelState.AddModelError("", "Sai thông tin."); return View();
            }
            catch (Exception ex) { ModelState.AddModelError("", "Lỗi: " + ex.Message); return View(); }
        }
        public ActionResult Logout() { FormsAuthentication.SignOut(); Session.Clear(); return RedirectToAction("Login"); }
        public ActionResult Dashboard() { try { using (var conn = new SqlConnection(_conn)) { conn.Open(); using (var cmd = new SqlCommand("SELECT COUNT(*) FROM products", conn)) ViewBag.ProductCount = (int)cmd.ExecuteScalar(); using (var cmd = new SqlCommand("SELECT COUNT(*) FROM suppliers", conn)) ViewBag.SupplierCount = (int)cmd.ExecuteScalar(); using (var cmd = new SqlCommand("SELECT COUNT(*) FROM stores", conn)) ViewBag.StoresCount = (int)cmd.ExecuteScalar(); } } catch { } return View(); }

        // --- KHO (LINQ) ---
        public ActionResult StockView(string search = "")
        {
            if (!HasPermission("STOCK_VIEW")) return RedirectToAction("AccessDenied");
            var dlo = new DataLoadOptions(); dlo.LoadWith<inventory>(i => i.product); dlo.LoadWith<inventory>(i => i.store); db.LoadOptions = dlo;
            var query = db.inventories.AsQueryable();
            if (!string.IsNullOrEmpty(search)) query = query.Where(i => i.product.tag.Contains(search) || i.product.sku.Contains(search));
            ViewBag.SearchTerm = search;
            return View(query.ToList());
        }

        [HttpGet]
        public ActionResult StockImport()
        {
            if (!HasPermission("STOCK_IMPORT")) return RedirectToAction("AccessDenied");
            ViewBag.Products = new SelectList(db.products.Where(p => p.actived == true).Select(p => new { p.id, p.tag }).ToList(), "id", "tag");
            ViewBag.Stores = new SelectList(db.stores.Select(s => new { s.id, s.tag }).ToList(), "id", "tag");
            return View();
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult StockImport(long product_id, long warehouse_id, int quantity, string note)
        {
            try
            {
                var inv = db.inventories.SingleOrDefault(i => i.id_products == product_id && i.id_stores == warehouse_id);
                if (inv == null) { inv = new inventory { id_products = product_id, id_stores = warehouse_id, quantity = 0, updated_at = DateTime.Now }; db.inventories.InsertOnSubmit(inv); }
                inv.quantity += quantity; inv.updated_at = DateTime.Now;
                db.stock_movements.InsertOnSubmit(new stock_movement { id_store = warehouse_id, id_product = product_id, quantity = quantity, type_movement = "IMPORT", note = note, created_at = DateTime.Now });
                db.SubmitChanges(); TempData["Success"] = "Nhập kho thành công!"; return RedirectToAction("StockView");
            }
            catch (Exception ex) { TempData["Error"] = ex.Message; return RedirectToAction("StockImport"); }
        }

        // --- NHÀ CUNG CẤP ---
        public ActionResult SupplierView(string search = "")
        {
            if (!HasPermission("SUPPLIER_VIEW")) return RedirectToAction("AccessDenied");
            var query = db.suppliers.AsQueryable();
            if (!string.IsNullOrEmpty(search)) query = query.Where(s => s.tag.Contains(search));
            ViewBag.SearchTerm = search; return View(query.ToList());
        }
        [HttpGet] public ActionResult SupplierManage() { return View(); }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SupplierManage(FormCollection form)
        {
            try { if (form["action"] == "add") { db.suppliers.InsertOnSubmit(new supplier { code_suppliers = "SUP" + DateTime.Now.Ticks.ToString().Substring(12), tag = form["name"], phone = form["phone"], email = form["email"], address = form["address"], product_category = "General", actived = true, created_at = DateTime.Now }); db.SubmitChanges(); TempData["Success"] = "Thêm thành công!"; } return RedirectToAction("SupplierView"); } catch (Exception ex) { TempData["Error"] = "Lỗi: " + ex.Message; return RedirectToAction("SupplierView"); }
        }

        // --- ĐƠN ĐẶT HÀNG ---
        public ActionResult PurchaseOrders(string search = "")
        {
            if (!HasPermission("PURCHASE_ORDER_VIEW")) return RedirectToAction("AccessDenied");
            var dlo = new DataLoadOptions(); dlo.LoadWith<purchase_order>(p => p.supplier); dlo.LoadWith<purchase_order>(p => p.store); db.LoadOptions = dlo;
            var query = db.purchase_orders.AsQueryable();
            if (!string.IsNullOrEmpty(search)) query = query.Where(p => p.code_purchase_orders.Contains(search));
            ViewBag.SearchTerm = search;
            return View(query.OrderByDescending(p => p.order_date).ToList());
        }

        [HttpGet]
        public ActionResult PurchaseOrderCreate()
        {
            if (!HasPermission("PURCHASE_ORDER_CREATE")) return RedirectToAction("AccessDenied");
            ViewBag.Suppliers = new SelectList(db.suppliers.Where(s => s.actived == true).ToList(), "id", "tag");
            ViewBag.Stores = new SelectList(db.stores.ToList(), "id", "tag");
            // Fix lỗi dynamic: Chuyển sang List<product> cụ thể
            ViewBag.Products = db.products.Where(p => p.actived == true).ToList().Select(p => new product { id = p.id, code_product = p.code_product, tag = p.tag, cost_price = p.cost_price }).ToList();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult PurchaseOrderCreate(long supplier_id, long store_id, DateTime expected_date, string note, List<long> productIds, List<int> quantities, List<decimal> prices)
        {
            try
            {
                using (var conn = new SqlConnection(_conn))
                {
                    conn.Open();
                    string poCode = "PO" + DateTime.Now.ToString("yyyyMMddHHmmss");
                    long orderId = 0;
                    using (var cmd = new SqlCommand("INSERT INTO purchase_orders (code_purchase_orders, id_supplier, id_store, order_date, expected_date, status_purchase, note, total) VALUES (@code, @sup, @store, GETDATE(), @expect, 'COMPLETED', @note, 0); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);", conn))
                    {
                        cmd.Parameters.AddWithValue("@code", poCode); cmd.Parameters.AddWithValue("@sup", supplier_id); cmd.Parameters.AddWithValue("@store", store_id); cmd.Parameters.AddWithValue("@expect", expected_date); cmd.Parameters.AddWithValue("@note", (object)note ?? DBNull.Value);
                        orderId = (long)cmd.ExecuteScalar();
                    }
                    decimal grandTotal = 0;
                    if (productIds != null)
                    {
                        for (int i = 0; i < productIds.Count; i++)
                        {
                            if (quantities[i] > 0)
                            {
                                decimal lineTotal = quantities[i] * prices[i]; grandTotal += lineTotal;
                                using (var cmdD = new SqlCommand("INSERT INTO purchase_order_items (id_purchase_order, id_product, line, quantity, unit_price, line_total) VALUES (@oid, @pid, @line, @qty, @price, @total)", conn))
                                {
                                    cmdD.Parameters.AddWithValue("@oid", orderId); cmdD.Parameters.AddWithValue("@pid", productIds[i]); cmdD.Parameters.AddWithValue("@line", i + 1); cmdD.Parameters.AddWithValue("@qty", quantities[i]); cmdD.Parameters.AddWithValue("@price", prices[i]); cmdD.Parameters.AddWithValue("@total", lineTotal);
                                    cmdD.ExecuteNonQuery();
                                }
                            }
                        }
                        using (var cmdU = new SqlCommand("UPDATE purchase_orders SET total = @total WHERE id = @id", conn)) { cmdU.Parameters.AddWithValue("@total", grandTotal); cmdU.Parameters.AddWithValue("@id", orderId); cmdU.ExecuteNonQuery(); }
                    }
                }
                TempData["Success"] = "Tạo đơn thành công!"; return RedirectToAction("PurchaseOrders");
            }
            catch (Exception ex) { TempData["Error"] = "Lỗi: " + ex.Message; return RedirectToAction("PurchaseOrderCreate"); }
        }

        // [FIX] CHI TIẾT ĐƠN HÀNG (CHUYỂN SANG LINQ)
        public ActionResult PurchaseOrderDetail(long id)
        {
            if (!HasPermission("PURCHASE_ORDER_VIEW")) return RedirectToAction("AccessDenied");

            // Eager Loading để tải dữ liệu liên kết
            var dlo = new DataLoadOptions();
            dlo.LoadWith<purchase_order>(p => p.supplier);
            dlo.LoadWith<purchase_order>(p => p.store);
            dlo.LoadWith<purchase_order>(p => p.purchase_order_items);
            dlo.LoadWith<purchase_order_item>(i => i.product);
            db.LoadOptions = dlo;

            var order = db.purchase_orders.SingleOrDefault(o => o.id == id);
            if (order == null) return HttpNotFound();

            // Truyền danh sách qua ViewBag để View hiển thị
            ViewBag.OrderItems = order.purchase_order_items.ToList();

            return View(order);
        }
    }
}