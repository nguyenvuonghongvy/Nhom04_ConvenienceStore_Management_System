using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace convenience_store.Services
{
    public class GeminiService
    {
        //vy
        //private readonly string _apiKey = "AIzaSyCrdbunmCSZ_4-UhHGHcPm0Iql_lcuP6xU";
        //private readonly string _apiKey = "AIzaSyCJVL68k9P6FadUTsLd8-3uvXUwPbGEwIU";
        // danh
        private readonly string _apiKey = "AIzaSyAACBcwaLv8wa-fgEZicZZ40WTfOm-qXU0";
        //an
        //private readonly string _apiKey = "AIzaSyD5xlLV66msAR0h0frgAG-CkXNfjvl3BoU";
        private readonly string _apiUrl = "https://generativelanguage.googleapis.com/v1/models/gemini-2.5-flash:generateContent";
        //private readonly string _apiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-pro:generateContent";



        public async Task<string> GenerateText(string prompt)
        {
            System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.Tls12;

            using (var client = new HttpClient())
            {
                var url = $"{_apiUrl}?key={_apiKey}";

                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            role = "user",
                            parts = new[] { new { text = prompt } }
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
                        dynamic jsonResponse = serializer.Deserialize<object>(responseString);
                        return jsonResponse["candidates"][0]["content"]["parts"][0]["text"];
                    }

                    if ((int)response.StatusCode == 429 || responseString.Contains("RESOURCE_EXHAUSTED"))
                    {
                        return "Hệ thống AI đang quá tải vì nhiều người dùng cùng lúc. Bạn vui lòng thử lại sau vài phút nhé 😊";
                    }

                    return "Xin lỗi, đã xảy ra lỗi khi xử lý yêu cầu. Vui lòng thử lại sau.";
                }
                catch (Exception ex)
                {
                    return "Xin lỗi, hệ thống đang bảo trì tính năng này. Vui lòng quay lại sau.";
                }
            }
        }
    }
}
