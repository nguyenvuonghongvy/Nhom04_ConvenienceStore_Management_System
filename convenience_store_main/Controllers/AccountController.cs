using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;

namespace convenience_store.Controllers
{
    public class AccountController : Controller
    {
        private readonly string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;

        // ========== LOGIN (GET) ==========
        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            if (User.Identity.IsAuthenticated)
                return RedirectToAction("Index", "Home");

            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // ========== LOGIN (POST) ==========
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public ActionResult Login(string username, string password, bool rememberMe = false, string returnUrl = null)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                ModelState.AddModelError("", "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.");
                return View();
            }

            try
            {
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
                            long accountId = Convert.ToInt64(reader["id"]);
                            string role = reader["roles"] == DBNull.Value
                                            ? "customer"
                                            : reader["roles"].ToString().ToLower();

                            if (role != "customer")
                            {
                                ModelState.AddModelError("", "Tài khoản này không được phép đăng nhập vào khu vực khách hàng.");
                                return View();
                            }

                            FormsAuthentication.SetAuthCookie(username, rememberMe);
                            Session["AccountId"] = accountId;
                            Session["Username"] = username;
                            Session["Role"] = role;


                            using (var db = new convenience_store_main.Models.DatabaseDataContextDataContext(_conn))
                            {
                                var acc = db.accounts.SingleOrDefault(a => a.id == accountId);
                                if (acc != null && acc.id_customer != null)
                                {
                                    Session["CustomerId"] = acc.id_customer;

                                    // Debug để kiểm tra
                                    System.Diagnostics.Debug.WriteLine($">>> [LOGIN FIX] Đã tìm thấy và lưu Session CustomerId: {acc.id_customer}");
                                }
                                else
                                {
                                    System.Diagnostics.Debug.WriteLine(">>> [LOGIN WARNING] Tài khoản này chưa liên kết với thông tin Khách hàng (id_customer is NULL)");
                                }
                            }
                            // ============================================================

                            TempData["SuccessLogin"] = "Đăng nhập thành công!";

                            if (!string.IsNullOrEmpty(returnUrl))
                                return Redirect(returnUrl);

                            return RedirectToAction("Index", "Home");
                        }
                        else
                        {
                            ModelState.AddModelError("", "Sai tên đăng nhập hoặc mật khẩu.");
                            return View();
                        }
                    }
                }
            }
            catch (SqlException)
            {
                ModelState.AddModelError("", "Không hợp lệ");
                return View();
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Đã xảy ra lỗi: " + ex.Message);
                return View();
            }
        }


        // ========== LOGOUT ==========
        [Authorize]
        public ActionResult Logout()
        {
            FormsAuthentication.SignOut();
            Session.Clear();
            Session.Abandon();

            if (Request.Cookies["ASP.NET_SessionId"] != null)
            {
                var cookie = new HttpCookie("ASP.NET_SessionId")
                {
                    Expires = DateTime.Now.AddDays(-1)
                };
                Response.Cookies.Add(cookie);
            }

            TempData["Info"] = "Bạn đã đăng xuất.";
            return RedirectToAction("Login", "Account");
        }

        // ========== ACCESS DENIED ==========
        public ActionResult AccessDenied()
        {
            Response.StatusCode = 403;
            return View();
        }

        // ========== REGISTER (GET) ==========
        [HttpGet]
        [AllowAnonymous]
        public ActionResult Register()
        {
            if (User.Identity.IsAuthenticated)
                return RedirectToAction("Index", "Home");

            return View();
        }

        // ========== REGISTER (POST) ==========
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public ActionResult Register(string full_name, string email, string phone, string password, string confirmPassword)
        {
            if (string.IsNullOrWhiteSpace(full_name) || string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ModelState.AddModelError("", "Vui lòng nhập đầy đủ thông tin.");
                return View();
            }

            if (password != confirmPassword)
            {
                ModelState.AddModelError("", "Mật khẩu nhập lại không khớp.");
                return View();
            }

            try
            {
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_create_customer_account", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@full_name", full_name);
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.Parameters.AddWithValue("@phone", phone);
                    cmd.Parameters.AddWithValue("@password_input", password);

                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            int success = Convert.ToInt32(reader["success"]);
                            string message = reader["message"].ToString();
                            string username = reader["username"] == DBNull.Value ? "" : reader["username"].ToString();

                            if (success == 1)
                            {
                                ViewBag.SuccessRegister = $"Đăng ký thành công! Tên tài khoản của bạn là: {username}";
                                ModelState.Clear();
                                return View();
                            }
                            else
                            {
                                ModelState.AddModelError("", message);
                                return View();
                            }
                        }
                        else
                        {
                            ModelState.AddModelError("", "Không có dữ liệu trả về từ server.");
                            return View();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "Lỗi: " + ex.Message);
                return View();
            }
        }

        [Authorize]
        public ActionResult Profile()
        {
            DataTable dt = new DataTable();
            long accountId = Convert.ToInt64(Session["AccountId"]);

            long customerId = 0;
            string username = "";

            try
            {
                // Lấy id_customer + username từ accounts
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("SELECT id_customer, username FROM accounts WHERE id = @id", conn))
                {
                    cmd.Parameters.AddWithValue("@id", accountId);
                    conn.Open();

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            customerId = Convert.ToInt64(reader["id_customer"]);
                            username = reader["username"].ToString();
                        }
                        else
                        {
                            ViewBag.Error = "Không tìm thấy tài khoản.";
                            return View();
                        }
                    }
                }

                // Gọi SP sp_customer_detail
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_customer_detail", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@id_customer", customerId);
                    cmd.Parameters.AddWithValue("@username", username);

                    using (var da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                if (dt.Rows.Count == 0)
                {
                    ViewBag.Error = "Không tìm thấy thông tin khách hàng.";
                    return View();
                }

                return View(dt.Rows[0]);
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi khi tải thông tin tài khoản: " + ex.Message;
                return View();
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public ActionResult UpdateProfile(string email, string password, string phone, string full_name, string address)
        {
            if (Session["AccountId"] == null)
            {
                return RedirectToAction("Login", "Account");
            }

            long accountId = Convert.ToInt64(Session["AccountId"]);
            string username = User.Identity.Name;

            try
            {
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_customer_update", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;

                    cmd.Parameters.AddWithValue("@account_id", accountId);
                    cmd.Parameters.AddWithValue("@full_name", (object)full_name ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@email", (object)email ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@phone", (object)phone ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@password", (object)password ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@address", (object)address ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@username", username);

                    conn.Open();
                    cmd.ExecuteNonQuery();
                }

                TempData["ProfileSuccess"] = "Cập nhật thông tin thành công!";
                return RedirectToAction("Profile");
            }
            catch (Exception ex)
            {
                TempData["ProfileError"] = "Lỗi khi cập nhật thông tin: " + ex.Message;
                return RedirectToAction("Profile");
            }
        }

    }
}
