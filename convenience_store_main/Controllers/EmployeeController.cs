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
    public class EmployeeController : Controller
    {
        private static string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;
        private DatabaseDataContextDataContext db = new DatabaseDataContextDataContext(_conn);

        protected override void Dispose(bool disposing) { if (disposing) db.Dispose(); base.Dispose(disposing); }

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
            if (role != "Employee") { filterContext.Result = RedirectToAction("AccessDenied", "Employee"); return; }
            base.OnActionExecuting(filterContext);
        }

        [AllowAnonymous] public ActionResult AccessDenied() { return View(); }


        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            if (User.Identity.IsAuthenticated && Session["Role"]?.ToString() == "Employee") return RedirectToAction("Dashboard");
            ViewBag.ReturnUrl = returnUrl; return View();
        }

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
                            if (!roleRaw.Contains("employee")) { ModelState.AddModelError("", "Không có quyền Nhân viên."); return View(); }
                            FormsAuthentication.SetAuthCookie(username, rememberMe);
                            Session["AccountId"] = Convert.ToInt64(reader["id"]);
                            Session["Username"] = username;
                            Session["Role"] = "Employee";
                            var accInfo = db.accounts.SingleOrDefault(a => a.username == username);
                            if (accInfo?.employee != null) { Session["EmployeeName"] = accInfo.employee.full_name; Session["EmployeeCode"] = accInfo.employee.code_employee; }
                            return RedirectToAction("Dashboard");
                        }
                    }
                }
                ModelState.AddModelError("", "Sai thông tin."); return View();
            }
            catch (Exception ex) { ModelState.AddModelError("", "Lỗi: " + ex.Message); return View(); }
        }

        public ActionResult Logout() { FormsAuthentication.SignOut(); Session.Clear(); return RedirectToAction("Login"); }
        public ActionResult Dashboard() { ViewBag.EmployeeName = Session["EmployeeName"]; ViewBag.EmployeeCode = Session["EmployeeCode"]; return View(); }

        // =========================================================
        // 2. QUẢN LÝ KHÁCH HÀNG
        // =========================================================
        public ActionResult CustomerList()
        {
            if (!HasPermission("CUSTOMER_VIEW")) return RedirectToAction("AccessDenied");

            // Truyền quyền xuống View để ẩn/hiện nút
            ViewBag.CanCreate = HasPermission("CUSTOMER_CREATE");
            ViewBag.CanUpdate = HasPermission("CUSTOMER_UPDATE");
            ViewBag.CanDelete = HasPermission("CUSTOMER_DELETE");
            ViewBag.CanDetail = HasPermission("CUSTOMER_DETAIL");
            ViewBag.CanViewLoyalty = HasPermission("CUSTOMER_LOYALTY_VIEW");

            return View(db.customers.OrderByDescending(c => c.created_at).ToList());
        }

        [HttpGet]
        public ActionResult CustomerCreate()
        {
            if (!HasPermission("CUSTOMER_CREATE")) return RedirectToAction("AccessDenied");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CustomerCreate(customer model)
        {
            if (!HasPermission("CUSTOMER_CREATE")) return RedirectToAction("AccessDenied");
            if (ModelState.IsValid)
            {
                try
                {
                    model.created_at = DateTime.Now; model.actived = true; model.loyalty_points = 0;
                    if (string.IsNullOrEmpty(model.code_customers)) model.code_customers = "CUS" + DateTime.Now.Ticks.ToString().Substring(12);
                    db.customers.InsertOnSubmit(model); db.SubmitChanges();
                    return RedirectToAction("CustomerList");
                }
                catch { }
            }
            return View(model);
        }

        [HttpGet]
        public ActionResult CustomerEdit(long id)
        {
            if (!HasPermission("CUSTOMER_UPDATE")) return RedirectToAction("AccessDenied");
            var cust = db.customers.SingleOrDefault(c => c.id == id);

            ViewBag.CanEditLoyalty = HasPermission("CUSTOMER_LOYALTY_UPDATE");
            return View(cust);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CustomerEdit(customer model)
        {
            if (!HasPermission("CUSTOMER_UPDATE")) return RedirectToAction("AccessDenied");
            var target = db.customers.SingleOrDefault(c => c.id == model.id);
            if (target != null)
            {
                target.full_name = model.full_name; target.phone = model.phone; target.email = model.email; target.address = model.address;
                // Chỉ sửa điểm nếu có quyền
                if (HasPermission("CUSTOMER_LOYALTY_UPDATE")) target.loyalty_points = model.loyalty_points;
                db.SubmitChanges(); return RedirectToAction("CustomerList");
            }
            return View(model);
        }

        public ActionResult CustomerDetail(long id)
        {
            if (!HasPermission("CUSTOMER_DETAIL")) return RedirectToAction("AccessDenied");
            var cust = db.customers.SingleOrDefault(c => c.id == id);
            if (cust == null) return HttpNotFound();

            ViewBag.CanViewLoyalty = HasPermission("CUSTOMER_LOYALTY_VIEW");

            var viewModel = new CustomerDetailViewModel
            {
                Code = cust.code_customers,
                FullName = cust.full_name,
                Phone = cust.phone ?? "---",
                Email = cust.email ?? "---",
                Address = cust.address ?? "---",
                CreatedAt = cust.created_at,
                LoyaltyPoints = cust.loyalty_points ?? 0,
                Tier = cust.tier ?? "Thành viên"
            };
            return View(viewModel);
        }

        public ActionResult CustomerDelete(long id)
        {
            if (!HasPermission("CUSTOMER_DELETE")) return RedirectToAction("AccessDenied");
            try { var c = db.customers.SingleOrDefault(x => x.id == id); db.customers.DeleteOnSubmit(c); db.SubmitChanges(); } catch { }
            return RedirectToAction("CustomerList");
        }

        // =========================================================
        // 3. SẢN PHẨM
        // =========================================================
        public ActionResult ProductList(string search = "")
        {
            if (!HasPermission("PRODUCT_VIEW")) return RedirectToAction("AccessDenied");
            var query = db.products.Where(p => p.actived == true);
            if (!string.IsNullOrEmpty(search)) query = query.Where(p => p.tag.Contains(search) || p.code_product.Contains(search));
            ViewBag.SearchTerm = search;

            ViewBag.CanDetail = HasPermission("PRODUCT_DETAIL"); 

            return View(query.OrderBy(p => p.tag).ToList());
        }

        public ActionResult ProductDetail(long id)
        {
            if (!HasPermission("PRODUCT_DETAIL")) return RedirectToAction("AccessDenied");
            var prod = db.products.SingleOrDefault(p => p.id == id);
            if (prod == null) return HttpNotFound();

            int currentStock = 0;
            if (prod.inventories != null && prod.inventories.Any()) currentStock = prod.inventories.Sum(x => x.quantity);
            ViewBag.CurrentStock = currentStock;

            return View(prod);
        }

        // =========================================================
        // 4. BÁN HÀNG (POS) & ĐƠN HÀNG
        // =========================================================
        public ActionResult OrderCreate()
        {
            if (!HasPermission("SO_CREATE")) return RedirectToAction("AccessDenied");

            ViewBag.CanDiscount = HasPermission("SO_DISCOUNT");
            ViewBag.ProductList = db.products.Where(p => p.actived == true).ToList();
            ViewBag.Stores = db.stores.ToList();

            return View();
        }

        [HttpPost]
        public ActionResult CheckCustomer(string phone)
        {
            var c = db.customers.FirstOrDefault(x => x.phone == phone);
            int points = 0;
            if (HasPermission("CUSTOMER_LOYALTY_VIEW")) points = c?.loyalty_points ?? 0;

            return Json(new { found = c != null, name = c?.full_name, points = points });
        }

        [HttpPost]
        public ActionResult SaveOrder(OrderViewModel data)
        {
            if (!HasPermission("SO_CREATE")) return Json(new { success = false, message = "Không có quyền tạo đơn." });

            try
            {
                var newOrder = new sales_order
                {
                    code_sales_orders = "SO" + DateTime.Now.ToString("yyyyMMddHHmmss"),
                    sold_at = DateTime.Now,
                    status_orders = "Completed",
                    subtotal = data.SubTotal,
                    discount = data.Discount,
                    total = data.Total,
                    payment_method = data.PaymentMethod,
                    id_store = data.StoreId
                };
                if (!string.IsNullOrEmpty(data.CustomerPhone))
                {
                    var cust = db.customers.FirstOrDefault(c => c.phone == data.CustomerPhone);
                    if (cust != null)
                    {
                        newOrder.id_customer = cust.id;
                        if (data.UsePoints && (cust.loyalty_points ?? 0) > 0)
                        {
                            if (HasPermission("CUSTOMER_LOYALTY_UPDATE"))
                            { 
                                decimal pDisc = Math.Min((decimal)(cust.loyalty_points * 1000), (data.SubTotal - data.Discount));
                                cust.loyalty_points -= (int)(pDisc / 1000);
                                newOrder.note = $"Dùng điểm: -{pDisc:N0}";
                            }
                        }
                        int pAdd = (int)(newOrder.total / 10000);
                        if (pAdd > 0 && HasPermission("CUSTOMER_LOYALTY_UPDATE")) cust.loyalty_points = (cust.loyalty_points ?? 0) + pAdd;
                    }
                }
                if (Session["AccountId"] != null)
                {
                    long aid = (long)Session["AccountId"];
                    var acc = db.accounts.SingleOrDefault(a => a.id == aid);
                    if (acc != null) newOrder.id_cashier = acc.id_employee;
                }
                db.sales_orders.InsertOnSubmit(newOrder); db.SubmitChanges();
                if (data.Items != null)
                {
                    int line = 1;
                    foreach (var item in data.Items)
                    {
                        int quantity = item.Quantity;
                        decimal price = item.Price;

                        decimal lineTotalCalculated = price * quantity;

                        db.sales_order_items.InsertOnSubmit(new sales_order_item
                        {
                            id_order = newOrder.id,
                            id_product = item.ProductId,
                            line = line++,
                            quantity = quantity,
                            unit_price = price,
                            line_total = lineTotalCalculated

                        });
                        //System.Diagnostics.Debug.WriteLine($"[DEBUG] ProductId={item.ProductId} - Qty={quantity} - Price={price} -LineTotal={lineTotalCalculated}");
                    }

                    db.SubmitChanges();
                    db.Refresh(System.Data.Linq.RefreshMode.OverwriteCurrentValues, newOrder);
                    db.Refresh(System.Data.Linq.RefreshMode.OverwriteCurrentValues, db.sales_order_items);

                }
                return Json(new { success = true, orderId = newOrder.code_sales_orders });
            }
            catch (Exception ex) { return Json(new { success = false, message = ex.Message }); }
        }

        public ActionResult OrderList()
        {
            if (!HasPermission("SO_VIEW")) return RedirectToAction("AccessDenied");
            ViewBag.CanDetail = HasPermission("SO_DETAIL");
            return View(db.sales_orders.OrderByDescending(o => o.sold_at).ToList());
        }

        //public ActionResult OrderDetail(long id)
        //{
        //    if (!HasPermission("SO_DETAIL")) return RedirectToAction("AccessDenied");
        //    var order = db.sales_orders.SingleOrDefault(o => o.id == id);
        //    if (order == null) return HttpNotFound();
        //    var items = (from d in db.sales_order_items join p in db.products on d.id_product equals p.id where d.id_order == id select new OrderDetailItemViewModel { ProductName = p.tag, UnitPrice = d.unit_price, Quantity = d.quantity, LineTotal = d.line_total }).ToList();
        //    var viewModel = new OrderDetailViewModel { Code = order.code_sales_orders, Status = order.status_orders, SoldAt = order.sold_at, EmployeeName = order.employee != null ? order.employee.full_name : "N/A", PaymentMethod = order.payment_method, CustomerName = order.customer != null ? order.customer.full_name : "Khách lẻ", CustomerPhone = order.customer != null ? order.customer.phone : "---", Note = order.note, SubTotal = order.subtotal, Discount = order.discount, Total = order.total, Items = items };
        //    return View(viewModel);
        //}
        public ActionResult OrderDetail(long id)
        {
            if (!HasPermission("SO_DETAIL")) return RedirectToAction("AccessDenied");

            var order = db.sales_orders.SingleOrDefault(o => o.id == id);
            if (order == null) return HttpNotFound();

            var items = order.sales_order_items
                             .Select(d => new OrderDetailItemViewModel
                             {
                                 ProductName = d.product != null ? d.product.tag : "Sản phẩm đã bị xóa",
                                 UnitPrice = d.unit_price,
                                 Quantity = d.quantity,
                                 LineTotal = d.line_total
                             })
                             .ToList();

            var viewModel = new OrderDetailViewModel
            {
                Code = order.code_sales_orders,
                Status = order.status_orders,
                SoldAt = order.sold_at,
                EmployeeName = order.employee != null ? order.employee.full_name : "N/A",
                PaymentMethod = order.payment_method,
                CustomerName = order.customer != null ? order.customer.full_name : "Khách lẻ",
                CustomerPhone = order.customer != null ? order.customer.phone : "---",
                Note = order.note,
                SubTotal = order.subtotal,
                Discount = order.discount,
                Total = order.total,
                Items = items 
            };

            // 4. Trả về View
            return View(viewModel);
        }
    }

    public class OrderViewModel { public decimal SubTotal { get; set; } public decimal Discount { get; set; } public decimal Total { get; set; } public long StoreId { get; set; } public string PaymentMethod { get; set; } public string CustomerPhone { get; set; } public bool UsePoints { get; set; } public List<OrderItemViewModel> Items { get; set; } }
    public class OrderItemViewModel { public long ProductId { get; set; } public int Quantity { get; set; } public decimal Price { get; set; } }
    public class OrderDetailViewModel { public string Code { get; set; } public string Status { get; set; } public DateTime? SoldAt { get; set; } public string EmployeeName { get; set; } public string PaymentMethod { get; set; } public string CustomerName { get; set; } public string CustomerPhone { get; set; } public string Note { get; set; } public decimal SubTotal { get; set; } public decimal Discount { get; set; } public decimal Total { get; set; } public List<OrderDetailItemViewModel> Items { get; set; } }
    public class OrderDetailItemViewModel { public string ProductName { get; set; } public decimal UnitPrice { get; set; } public int Quantity { get; set; } public decimal LineTotal { get; set; } }
    public class CustomerDetailViewModel { public string Code { get; set; } public string FullName { get; set; } public string Phone { get; set; } public string Email { get; set; } public string Address { get; set; } public DateTime? CreatedAt { get; set; } public int LoyaltyPoints { get; set; } public string Tier { get; set; } }
}