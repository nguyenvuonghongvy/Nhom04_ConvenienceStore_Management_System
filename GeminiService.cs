using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace convenience_store_main.Services
{
    public class GeminiService
    {
        // Thay API Key của bạn vào đây
        private readonly string _apiKey = "AIzaSyCJVL68k9P6FadUTsLd8-3uvXUwPbGEwIU";
        private readonly string _apiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-1.5-flash:generateContent";

        public async Task<string> GenerateText(string prompt)
        {
            using (var client = new HttpClient())
            {
                var url = $"{_apiUrl}?key={_apiKey}";

                // Cấu trúc JSON gửi đi theo chuẩn Gemini API
                var requestBody = new
                {
                    contents = new[]
                    {
                        new {
                            parts = new[]
                            {
                                new { text = prompt }
                            }
                        }
                    }
                };

                var serializer = new JavaScriptSerializer();
                var jsonContent = serializer.Serialize(requestBody);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                try
                {
                    var response = await client.PostAsync(url, content);
                    var responseString = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        // Parse kết quả trả về để lấy phần text
                        // Cấu trúc JSON trả về khá sâu, ta dùng dynamic để lấy cho nhanh
                        dynamic jsonResponse = serializer.Deserialize<object>(responseString);
                        var candidates = jsonResponse["candidates"];
                        var contentObj = candidates[0]["content"];
                        var parts = contentObj["parts"];
                        var text = parts[0]["text"];

                        return text;
                    }
                    else
                    {
                        return "Lỗi từ Google API: " + responseString;
                    }
                }
                catch (Exception ex)
                {
                    return "Lỗi hệ thống: " + ex.Message;
                }
            }
        }
    }
}