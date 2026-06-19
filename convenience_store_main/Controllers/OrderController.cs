using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web.Mvc;
using convenience_store_main.Models;
using PagedList;

namespace convenience_store_main.Controllers
{
    public class CartController : Controller
    {
        private readonly string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;

        private List<Cart> GetCart()
        {
            var cart = Session["Cart"] as List<Cart>;
            if (cart == null)
            {
                cart = new List<Cart>();
                Session["Cart"] = cart;
            }
            return cart;
        }

        [HttpGet]
        public ActionResult Index()
        {
            var cart = GetCart();
            ViewBag.Total = cart.Sum(i => i.Total);
            return View(cart);
        }

        [HttpGet]
        public ActionResult AddToCart(int id, string tag, decimal sale_price, string image)
        {
            var cart = GetCart();
            var item = cart.FirstOrDefault(i => i.ProductId == id);

            if (item != null)
            {
                item.Quantity++;
            }
            else
            {
                cart.Add(new Cart
                {
                    ProductId = id,
                    ProductName = tag,
                    Price = sale_price,
                    Quantity = 1,
                    Image = image
                });
            }

            Session["Cart"] = cart;

            TempData["CartCount"] = cart.Sum(i => i.Quantity);

            TempData["SuccessCart"] = "Đã thêm sản phẩm vào giỏ!";
            return RedirectToAction("Index", "Product");
        }

        [HttpPost]
        public ActionResult UpdateQuantity(int id, int quantity)
        {
            var cart = GetCart();
            var item = cart.FirstOrDefault(i => i.ProductId == id);

            if (item != null && quantity > 0)
            {
                item.Quantity = quantity;
            }

            Session["Cart"] = cart;
            return RedirectToAction("Index");
        }

        [HttpPost]
        public ActionResult Remove(int id)
        {
            var cart = GetCart();
            var item = cart.FirstOrDefault(i => i.ProductId == id);

            if (item != null)
            {
                cart.Remove(item);
            }

            Session["Cart"] = cart;
            TempData["Info"] = "Đã xóa sản phẩm khỏi giỏ.";
            return RedirectToAction("Index");
        }

        [HttpPost]
        public ActionResult Clear()
        {
            Session["Cart"] = new List<Cart>();
            TempData["Info"] = "Giỏ hàng đã được làm trống.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        [Authorize]
        public ActionResult Checkout()
        {
            var cart = GetCart();
            if (!cart.Any())
            {
                TempData["Warning"] = "Giỏ hàng của bạn đang trống!";
                return RedirectToAction("Index");
            }

            ViewBag.Total = cart.Sum(i => i.Total);
            return View(cart);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult CheckoutConfirm(string paymentMethod, string note)
        {
            try
            {
                var cart = Session["Cart"] as List<Cart>;
                if (cart == null || !cart.Any())
                {
                    TempData["Warning"] = "Giỏ hàng trống!";
                    return RedirectToAction("Index", "Cart");
                }

                string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;
                if (string.IsNullOrWhiteSpace(_conn))
                {
                    TempData["Error"] = "Không thể kết nối cơ sở dữ liệu!";
                    return RedirectToAction("Index", "Product");
                }

                using (SqlConnection conn = new SqlConnection(_conn))
                {
                    conn.Open();

                    // ==== THÔNG TIN CHUNG CỦA ĐƠN HÀNG ====
                    string code = "SO" + DateTime.Now.ToString("yyyyMMddHHmmss");
                    int idStore = 1;
                    int idCashier = 1;

                    // Lấy ID khách hàng từ Session (nếu có)
                    int idCustomer = Session["CustomerId"] != null ? Convert.ToInt32(Session["CustomerId"]) : 1;

                    // ==== THÊM ĐƠN HÀNG CHÍNH ====
                    SqlCommand cmd = new SqlCommand(@"
                        INSERT INTO dbo.sales_orders 
                        (code_sales_orders, id_store, id_cashier, id_customer, sold_at, status_orders, note, subtotal, discount, total, payment_method)
                        VALUES (@code, @id_store, @id_cashier, @id_customer, @sold_at, @status, @note, @subtotal, @discount, @total, @payment_method);
                        SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
                    ", conn);

                    cmd.Parameters.AddWithValue("@code", code);
                    cmd.Parameters.AddWithValue("@id_store", idStore);
                    cmd.Parameters.AddWithValue("@id_cashier", idCashier);
                    cmd.Parameters.AddWithValue("@id_customer", idCustomer);
                    cmd.Parameters.AddWithValue("@sold_at", DateTime.Now);
                    cmd.Parameters.AddWithValue("@status", "Completed");
                    cmd.Parameters.AddWithValue("@note", string.IsNullOrEmpty(note) ? DBNull.Value : (object)note);
                    cmd.Parameters.AddWithValue("@subtotal", cart.Sum(i => i.Total));
                    cmd.Parameters.AddWithValue("@discount", 0);
                    cmd.Parameters.AddWithValue("@total", cart.Sum(i => i.Total));
                    cmd.Parameters.AddWithValue("@payment_method", paymentMethod);

                    long orderId = Convert.ToInt64(cmd.ExecuteScalar());

                    // ==== THÊM CÁC DÒNG SẢN PHẨM CHI TIẾT ====
                    int line = 1;
                    foreach (var item in cart)
                    {
                        SqlCommand detail = new SqlCommand(@"
                            INSERT INTO dbo.sales_order_items 
                            (id_order, line, id_product, quantity, unit_price, discount, line_total) 
                            VALUES (@id_order, @line, @id_prod, @quantity, @unit_price, @discount, @line_total);
                        ", conn);

                        detail.Parameters.AddWithValue("@id_order", orderId);
                        detail.Parameters.AddWithValue("@line", line++);
                        detail.Parameters.AddWithValue("@id_prod", item.ProductId);
                        detail.Parameters.AddWithValue("@quantity", item.Quantity);
                        detail.Parameters.AddWithValue("@unit_price", item.Price);
                        detail.Parameters.AddWithValue("@discount", 0);
                        detail.Parameters.AddWithValue("@line_total", item.Total);
                        detail.ExecuteNonQuery();
                    }

                    // ==== DỌN GIỎ HÀNG SAU THANH TOÁN ====
                    Session["Cart"] = null;

                    TempData["Success"] = "Thanh toán thành công! Đơn hàng của bạn đã được lưu.";

                    // ==== CHUYỂN SANG TRANG XEM HÓA ĐƠN ====
                    return RedirectToAction("Receipt", new { id = orderId });
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xử lý thanh toán: " + ex.Message;
                return RedirectToAction("Index", "Cart");
            }
        }


        [Authorize]
        public ActionResult Receipt(long id)
        {
            using (var conn = new SqlConnection(_conn))
            {
                conn.Open();
                var ds = new DataSet();

                using (var cmd = new SqlCommand(@"
                    SELECT * FROM sales_orders WHERE id = @id;

                    SELECT 
                        soi.*, 
                        p.tag AS product_name,
                        p.image --
                    FROM sales_order_items soi
                    JOIN products p ON soi.id_product = p.id
                    WHERE soi.id_order = @id;
                ", conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var adapter = new SqlDataAdapter(cmd))
                    {
                        adapter.Fill(ds);
                    }
                }

                return View(ds);
            }
        }
        [Authorize]
        public ActionResult MyOrders(int? page, DateTime? fromDate, DateTime? toDate)
        {
            if (Session["CustomerId"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            long customerId = Convert.ToInt64(Session["CustomerId"]);
            string username = Session["Username"] != null ? Session["Username"].ToString() : "";

            DataTable dt = new DataTable();

            try
            {
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_customer_orders", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@customerId", customerId);
                    cmd.Parameters.AddWithValue("@username", username);
                    cmd.Parameters.AddWithValue("@fromDate", fromDate.HasValue ? (object)fromDate.Value : DBNull.Value);
                    cmd.Parameters.AddWithValue("@toDate", toDate.HasValue ? (object)toDate.Value : DBNull.Value);

                    conn.Open();
                    using (var adapter = new SqlDataAdapter(cmd))
                    {
                        adapter.Fill(dt);
                    }
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi tải dữ liệu: " + ex.Message;
                return View(new List<MyOrderViewModel>().ToPagedList(1, 10));
            }

            var listOrders = new List<MyOrderViewModel>();
            if (dt != null && dt.Rows.Count > 0)
            {
                foreach (DataRow row in dt.Rows)
                {
                    listOrders.Add(new MyOrderViewModel
                    {
                        Id = Convert.ToInt64(row["id"]),
                        Code = row["code_sales_orders"].ToString(),
                        SoldAt = row["sold_at"] != DBNull.Value ? Convert.ToDateTime(row["sold_at"]) : DateTime.MinValue,
                        Total = row["total"] != DBNull.Value ? Convert.ToDecimal(row["total"]) : 0,
                        Status = row["status_orders"] != DBNull.Value ? row["status_orders"].ToString() : "Unknown"
                    });
                }
            }

            ViewBag.FromDate = fromDate;
            ViewBag.ToDate = toDate;

            int pageSize = 10;
            int pageNumber = (page ?? 1);

            return View(listOrders.ToPagedList(pageNumber, pageSize));
        }
    }
}
