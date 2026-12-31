using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;

namespace ViviliamTest
{
    [TestClass]
    public class FileControllerTests
    {
        private Mock<IWebHostEnvironment> _mockEnv = null!;
        private FileController _controller = null!;

        private static IConfiguration Config(string? cdnBaseUrl = null) =>
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Assets:CdnBaseUrl"] = cdnBaseUrl })
                .Build();

        [TestInitialize]
        public void Setup()
        {
            _mockEnv = new Mock<IWebHostEnvironment>();
            _mockEnv.Setup(env => env.WebRootPath).Returns("wwwroot");
            _controller = new FileController(_mockEnv.Object, Config());
        }

        [TestMethod]
        public void GetImage_json_InvalidFileName_ReturnsBadRequest()
        {
            var result = _controller.GetImage_json(string.Empty);

            var badRequestResult = result as BadRequestObjectResult;
            Assert.IsNotNull(badRequestResult);
            Assert.AreEqual("Invalid file name.", badRequestResult.Value);
        }

        [TestMethod]
        public void GetImage_json_FileExists_ReturnsPhysicalFile()
        {
            var fileName = "validFileName.json";
            var filePath = Path.Combine("wwwroot/assets/voiceover/", fileName);
            Directory.CreateDirectory("wwwroot/assets/voiceover/");
            System.IO.File.WriteAllText(filePath, "{}");

            try
            {
                var result = _controller.GetImage_json(fileName);

                var physicalFileResult = result as PhysicalFileResult;
                Assert.IsNotNull(physicalFileResult);
                Assert.AreEqual("application/json", physicalFileResult.ContentType);
                Assert.AreEqual(Path.GetFullPath(filePath), physicalFileResult.FileName);
            }
            finally
            {
                System.IO.File.Delete(filePath);
            }
        }

        [TestMethod]
        public void GetImage_json_FileNotExists_ReturnsNotFound()
        {
            var result = _controller.GetImage_json("nonExistentFile.json");

            var notFoundResult = result as NotFoundObjectResult;
            Assert.IsNotNull(notFoundResult);
            Assert.AreEqual("File not found.", notFoundResult.Value);
        }

        [TestMethod]
        [DataRow("../appsettings.json")]
        [DataRow("..\\appsettings.json")]
        [DataRow("..")]
        [DataRow(".")]
        [DataRow("/etc/passwd")]
        [DataRow("C:\\Windows\\win.ini")]
        [DataRow("a/../../b.mp3")]
        [DataRow("")]
        public void GetAudio_UnsafeFileName_ReturnsBadRequest(string audioName)
        {
            Assert.IsInstanceOfType(_controller.GetAudio(audioName), typeof(BadRequestObjectResult));
        }

        [TestMethod]
        public void GetAudio_UnsafeFileName_ReturnsBadRequest_EvenWithCdn()
        {
            var controller = new FileController(_mockEnv.Object, Config("https://cdn.example.com"));

            Assert.IsInstanceOfType(controller.GetAudio("../secret.mp3"), typeof(BadRequestObjectResult));
        }

        [TestMethod]
        public void GetAudio_FileExists_ReturnsRangeEnabledPhysicalFile()
        {
            var filePath = Path.Combine("wwwroot/assets/audio/", "track_1.mp3");
            Directory.CreateDirectory("wwwroot/assets/audio/");
            System.IO.File.WriteAllBytes(filePath, new byte[] { 0 });

            try
            {
                var result = _controller.GetAudio("track_1.mp3") as PhysicalFileResult;

                Assert.IsNotNull(result);
                Assert.AreEqual("audio/mpeg", result.ContentType);
                Assert.IsTrue(result.EnableRangeProcessing);
                Assert.AreEqual(Path.GetFullPath(filePath), result.FileName);
            }
            finally
            {
                System.IO.File.Delete(filePath);
            }
        }

        [TestMethod]
        public void GetAudio_FileMissing_ReturnsNotFound()
        {
            Assert.IsInstanceOfType(_controller.GetAudio("missing.mp3"), typeof(NotFoundObjectResult));
        }

        [TestMethod]
        [DataRow("https://cdn.example.com")]
        [DataRow("https://cdn.example.com/")]
        public void Assets_WithCdnConfigured_RedirectToCdn(string cdn)
        {
            var controller = new FileController(_mockEnv.Object, Config(cdn))
            {
                ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext() }
            };

            var audio = controller.GetAudio_Psalms("Psalm 23.mp3") as RedirectResult;
            var image = controller.GetImage("1.jpg") as RedirectResult;

            Assert.IsNotNull(audio);
            Assert.AreEqual("https://cdn.example.com/assets/audio/Psalms/Psalm%2023.mp3", audio.Url);
            Assert.IsNotNull(image);
            Assert.AreEqual("https://cdn.example.com/assets/homeimages/1.jpg", image.Url);
        }
    }
}
