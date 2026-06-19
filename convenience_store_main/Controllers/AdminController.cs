using convenience_store_main.Models;
using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web.Mvc;
using System.Web.Security;

namespace convenience_store.Controllers
{
    [Authorize]
    public class AdminController : Controller
    {
        private static string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;
        private DatabaseDataContextDataContext db = new DatabaseDataContextDataContext(_conn);

        protected override void Dispose(bool disposing) { if (disposing) db.Dispose(); base.Dispose(disposing); }

        // Helper Check quyền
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
            if (role != "Admin") { filterContext.Result = RedirectToAction("AccessDenied", "Admin"); return; }
            base.OnActionExecuting(filterContext);
        }

        [AllowAnonymous] public ActionResult AccessDenied() { return View(); }

        // --- LOGIN ---
        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            if (User.Identity.IsAuthenticated && Session["Role"]?.ToString() == "Admin") return RedirectToAction("Dashboard");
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
                            if (!roleRaw.Contains("admin")) { ModelState.AddModelError("", "Không có quyền Admin."); return View(); }
                            FormsAuthentication.SetAuthCookie(username, rememberMe);
                            Session["AccountId"] = Convert.ToInt64(reader["id"]);
                            Session["Username"] = username;
                            Session["Role"] = "Admin";
                            return RedirectToAction("Dashboard");
                        }
                    }
                }
                ModelState.AddModelError("", "Sai thông tin."); return View();
            }
            catch (Exception ex) { ModelState.AddModelError("", "Lỗi: " + ex.Message); return View(); }
        }

        public ActionResult Logout() { FormsAuthentication.SignOut(); Session.Clear(); return RedirectToAction("Login"); }

        // --- DASHBOARD (Chỉ đếm Tài khoản và Nhân viên) ---
        public ActionResult Dashboard()
        {
            try
            {
                using (var conn = new SqlConnection(_conn))
                {
                    conn.Open();
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM accounts", conn)) ViewBag.UserCount = (int)cmd.ExecuteScalar();
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM employees", conn)) ViewBag.EmployeeCount = (int)cmd.ExecuteScalar();
                }
            }
            catch { }
            return View();
        }

        // --- QUẢN LÝ TÀI KHOẢN (ĐÃ CÓ TÌM KIẾM) ---
        public ActionResult UserList(string search = "")
        {
            if (!HasPermission("SYSTEM_USER_VIEW")) return RedirectToAction("AccessDenied");

            // 1. Khởi tạo truy vấn
            var query = db.accounts.AsQueryable();

            // 2. Logic tìm kiếm: Username, Email hoặc Role
            if (!string.IsNullOrEmpty(search))
            {
                search = search.Trim(); // Xóa khoảng trắng thừa
                query = query.Where(a => a.username.Contains(search) ||
                                         a.email.Contains(search) ||
                                         a.roles.Contains(search));
            }

            // 3. Lưu từ khóa để hiển thị lại trên View
            ViewBag.SearchTerm = search;

            // 4. Trả về kết quả
            return View(query.OrderByDescending(a => a.created_at).ToList());
        }

        // --- TẠO TÀI KHOẢN MỚI ---
        [HttpGet]
        public ActionResult UserCreate()
        {
            if (!HasPermission("SYSTEM_USER_CREATE")) return RedirectToAction("AccessDenied");
            ViewBag.EmployeeList = new SelectList(db.employees, "id", "full_name");
            ViewBag.CustomerList = new SelectList(db.customers, "id", "full_name");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UserCreate(account model)
        {
            if (!HasPermission("SYSTEM_USER_CREATE")) return RedirectToAction("AccessDenied");
            ViewBag.EmployeeList = new SelectList(db.employees, "id", "full_name");
            ViewBag.CustomerList = new SelectList(db.customers, "id", "full_name");
            // 1. Kiểm tra trùng Username
            if (db.accounts.Any(a => a.username == model.username))
            {
                ModelState.AddModelError("username", "Tên đăng nhập này đã tồn tại, vui lòng chọn tên khác.");
                return View(model);
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // 2. Gán giá trị mặc định
                    model.created_at = DateTime.Now;
                    model.actived = true;

                    if (string.IsNullOrEmpty(model.roles)) model.roles = "Employee";

                    // 3. Lưu vào DB
                    db.accounts.InsertOnSubmit(model);
                    db.SubmitChanges();

                    // 4. Thông báo và chuyển hướng
                    TempData["SuccessAddUser"] = "Tạo tài khoản thành công!";
                    return RedirectToAction("UserList");
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", "Lỗi hệ thống: " + ex.Message);
                }
            }
            return View(model);
        }

        [HttpGet]
        public ActionResult UserEdit(long id)
        {
            if (!HasPermission("SYSTEM_USER_UPDATE")) return RedirectToAction("AccessDenied");
            var acc = db.accounts.SingleOrDefault(a => a.id == id);
            if (acc == null) return HttpNotFound();
            ViewBag.CanAssignRole = HasPermission("SYSTEM_ROLE_ASSIGN");
            return View(acc);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult UserEdit(account model)
        {
            if (!HasPermission("SYSTEM_USER_UPDATE")) return RedirectToAction("AccessDenied");
            var target = db.accounts.SingleOrDefault(a => a.id == model.id);
            if (target != null)
            {
                target.email = model.email; target.password = model.password; target.actived = true; target.updated_at = DateTime.Now;
                if (HasPermission("SYSTEM_ROLE_ASSIGN")) target.roles = model.roles;
                db.SubmitChanges(); return RedirectToAction("UserList");
            }
            return View(model);
        }

        public ActionResult UserDelete(long id)
        {
            if (!HasPermission("SYSTEM_USER_DELETE")) return RedirectToAction("AccessDenied");
            try
            {
                var acc = db.accounts.SingleOrDefault(a => a.id == id);
                if (acc != null)
                {
                    var perms = db.group_permissions.Where(g => g.username == acc.username).ToList();
                    db.group_permissions.DeleteAllOnSubmit(perms);
                    db.accounts.DeleteOnSubmit(acc); db.SubmitChanges();
                }
            }
            catch { }
            return RedirectToAction("UserList");
        }
    }
}