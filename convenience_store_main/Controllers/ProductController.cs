using convenience_store_main.Models;
using PagedList;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Web.Mvc;

namespace convenience_store_main.Controllers
{
    [Authorize]
    public class ProductController : Controller
    {
        private readonly string _conn = ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;

        [HttpGet]
        [AllowAnonymous]
        [Authorize]
        public ActionResult Index(string search, string category, int? page)
        {
            DataTable dt = new DataTable();
            string username = User.Identity.Name;

            try
            {
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_product_view", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@username", string.IsNullOrEmpty(username) ? "" : username);

                    conn.Open();
                    using (var da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                var productList = new List<product>();
                if (dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        var p = new product
                        {
                            id = Convert.ToInt64(row["id"]),
                            tag = row["tag"].ToString(),
                            code_product = row["code_product"] != DBNull.Value ? row["code_product"].ToString() : "",
                            sale_price = row["sale_price"] != DBNull.Value ? Convert.ToDecimal(row["sale_price"]) : 0,
                            image = row["image"] != DBNull.Value ? row["image"].ToString() : "",
                            brand = row.Table.Columns.Contains("brand") && row["brand"] != DBNull.Value ? row["brand"].ToString() : ""
                        };

                        if (row.Table.Columns.Contains("category_name") && row["category_name"] != DBNull.Value)
                        {
                            p.category = new category { tag = row["category_name"].ToString() };
                        }

                        if (row.Table.Columns.Contains("unit_name") && row["unit_name"] != DBNull.Value)
                        {
                            p.unit = new unit { tag = row["unit_name"].ToString() };
                        }
                        // ---------------------------------------------------

                        productList.Add(p);
                    }
                }

                if (!string.IsNullOrEmpty(search))
                {
                    search = search.ToLower().Trim();
                    productList = productList.FindAll(p =>
                        (p.tag != null && p.tag.ToLower().Contains(search)) ||
                        (p.code_product != null && p.code_product.ToLower().Contains(search))
                    );
                }

                if (!string.IsNullOrEmpty(category))
                {
                    productList = productList.FindAll(p =>
                        p.category != null && p.category.tag == category
                    );
                }

                int pageSize = 12;
                int pageNumber = (page ?? 1);

                ViewBag.SearchTerm = search;
                ViewBag.CategoryFilter = category;

                return View(productList.ToPagedList(pageNumber, pageSize));
            }
            catch (SqlException ex)
            {
                ViewBag.Error = "Lỗi kết nối CSDL: " + ex.Message;
                return View(new List<product>().ToPagedList(1, 1));
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi hệ thống: " + ex.Message;
                return View(new List<product>().ToPagedList(1, 1));
            }
        }


        [HttpGet]
        [AllowAnonymous]
        public ActionResult Details(long id)
        {
            DataTable dt = new DataTable();
            string username = User.Identity.Name;

            try
            {
                using (var conn = new SqlConnection(_conn))
                using (var cmd = new SqlCommand("sp_product_detail", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.Parameters.AddWithValue("@id_product", id);
                    cmd.Parameters.AddWithValue("@username", username);

                    conn.Open();
                    using (var da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                if (dt.Rows.Count == 0)
                {
                    ViewBag.Error = "Không tìm thấy sản phẩm hoặc bạn không có quyền xem.";
                    return View();
                }

                return View(dt.Rows[0]);
            }
            catch (SqlException ex)
            {
                ViewBag.Error = "Lỗi quyền hạn hoặc truy vấn dữ liệu: " + ex.Message;
                return View();
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Lỗi khi tải thông tin sản phẩm: " + ex.Message;
                return View();
            }
        }
    }
}
