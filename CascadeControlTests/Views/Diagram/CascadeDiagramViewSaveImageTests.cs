using CascadeControl.Trees;
using CascadeControl.Views.Diagram;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace CascadeControlTests.Views.Diagram
{
    /// <summary>
    /// <see cref="CascadeDiagramView.SaveImage"/>：依目前倍率輸出整張圖，副檔名決定 PNG 或 BMP。
    /// </summary>
    [TestClass]
    public class CascadeDiagramViewSaveImageTests
    {
        private string _folder;

        [TestInitialize]
        public void Initialize()
        {
            _folder = Path.Combine(Path.GetTempPath(), "CascadeSaveImageTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        [TestMethod]
        public void SaveImage_UsesCurrentZoom_AndFormatFromExtension()
        {
            using (var view = CreateView())
            {
                var png1 = Path.Combine(_folder, "zoom1.png");
                view.SaveImage(png1);

                view.ZoomFactor = 2f;
                var png2 = Path.Combine(_folder, "zoom2.png");
                var bmp2 = Path.Combine(_folder, "zoom2.BMP");
                view.SaveImage(png2);
                view.SaveImage(bmp2);

                using (var image1 = Image.FromFile(png1))
                using (var image2 = Image.FromFile(png2))
                using (var imageBmp = Image.FromFile(bmp2))
                {
                    Assert.AreEqual(ImageFormat.Png.Guid, image1.RawFormat.Guid);
                    Assert.AreEqual(ImageFormat.Png.Guid, image2.RawFormat.Guid);
                    Assert.AreEqual(ImageFormat.Bmp.Guid, imageBmp.RawFormat.Guid);

                    Assert.IsTrue(Math.Abs(image2.Width - (image1.Width * 2)) <= 2, $"兩倍寬：{image1.Width} → {image2.Width}");
                    Assert.IsTrue(Math.Abs(image2.Height - (image1.Height * 2)) <= 2, $"兩倍高：{image1.Height} → {image2.Height}");
                    Assert.AreEqual(image2.Size, imageBmp.Size);
                }
            }
        }

        [TestMethod]
        public void CanSaveImage_FalseWithoutTree()
        {
            using (var view = new CascadeDiagramView())
            {
                Assert.IsFalse(view.CanSaveImage);
                Assert.IsFalse(view.SaveImageAs(), "沒有樹時不開對話框");
            }
        }

        private static CascadeDiagramView CreateView()
        {
            var tree = new MenuTree();
            var root = tree.AddPath("Root");
            root.GetOrAddChild("A");
            root.GetOrAddChild("B");

            var view = new CascadeDiagramView();
            view.SetTree(tree);
            view.SetExpanded(root, true);
            Assert.IsTrue(view.CanSaveImage);
            return view;
        }
    }
}
