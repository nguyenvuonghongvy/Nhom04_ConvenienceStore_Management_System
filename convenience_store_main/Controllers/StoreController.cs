using convenience_store_main.Models;
using PagedList; // Nhớ thêm thư viện này
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web.Mvc;

namespace convenience_store_main.Controllers
{
    public class StoreController : Controller
    {
        private readonly string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;

        [HttpGet]
        [AllowAnonymous]
        [Authorize]

        public ActionResult Index(int? page, string search)
        {
            DataTable dt = new DataTable();
            string username = User.Identity.IsAuthenticated ? User.Identity.Name : "";

            try
            {
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_store_view", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@username", username);

                    conn.Open();
                    using (var da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                var storeList = new List<store>();
                if (dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        storeList.Add(new store
                        {
                            id = Convert.ToInt64(row["id"]),
                            code_stores = row["code_stores"] != DBNull.Value ? row["code_stores"].ToString() : "",
                            tag = row["tag"].ToString(),
                            address = row["address"] != DBNull.Value ? row["address"].ToString() : "",
                            phone = row["phone"] != DBNull.Value ? row["phone"].ToString() : "",
                            image = row["image"] != DBNull.Value ? row["image"].ToString() : ""
                        });
                    }
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower().Trim();
                    storeList = storeList.Where(s =>
                        s.tag.ToLower().Contains(search) ||
                        s.code_stores.ToLower().Contains(search) ||
                        s.address.ToLower().Contains(search)
                    ).ToList();
                }

                int pageSize = 9;
                int pageNumber = (page ?? 1);

                ViewBag.SearchTerm = search;

                return View(storeList.ToPagedList(pageNumber, pageSize));
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi tải danh sách cửa hàng: " + ex.Message;
                return View(new List<store>().ToPagedList(1, 1));
            }
        }
    }
}