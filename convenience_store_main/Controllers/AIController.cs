using convenience_store_main.Models; 
using convenience_store.Services;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;

namespace convenience_store.Controllers
{
    public class AIController : Controller
    {
        private GeminiService _geminiService = new GeminiService();
        private static string _conn = System.Configuration.ConfigurationManager.ConnectionStrings["DefaultConnection"]?.ConnectionString;
        private DatabaseDataContextDataContext db = new DatabaseDataContextDataContext(_conn);

        // 1. GET: Hiển thị giao diện Chat (Bổ sung phần này)
        [Authorize]
        public ActionResult Index()
        {
            return View();
        }

        // 2. POST: API xử lý câu hỏi
        [HttpPost]
        public async Task<ActionResult> AskChef(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return Json(new { success = false, answer = "Bạn cần mình giúp gì nào?" });

            try
            {
                var products = db.products.Where(p => p.actived == true) 
                                          .Select(p => p.tag)
                                          .Take(171)
                                          .ToList();

                string menu = string.Join(", ", products);
                var stores = db.stores.Select(s => $"{s.tag} tại {s.address}")
                                      .ToList();
                string storeList = string.Join("; ", stores);

                if (string.IsNullOrWhiteSpace(storeList))
                {
                    storeList = "Xin lỗi, hiện tại hệ thống chưa cập nhật chi nhánh cửa hàng.";
                }
                string prompt = $@"
                    Bạn là nhân viên bán hàng vui tính tại cửa hàng tiện lợi H2O.
                    Menu hiện tại gồm: {menu}.
                    Khách hỏi: ""{message}""
                    Hãy trả lời ngắn gọn (dưới 100 chữ), gợi ý món có trong menu. 
                    Nếu món khách hỏi không có, hãy xin lỗi và gợi ý món tương tự trong menu trên.
                    Dùng emoji 😊 để thân thiện.
                ";

                string aiResponse = await _geminiService.GenerateText(prompt);
                return Json(new { success = true, answer = aiResponse });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, answer = "Lỗi hệ thống: " + ex.Message });
            }
        }
    }
}