using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace PidNavigator.Cad.Navigation
{
    /// <summary>
    /// 视口平移。硬要求：**只改视口中心，绝不改缩放比例**。
    ///
    /// 官方语义：
    ///   ViewTableRecord.CenterPoint  —— DCS 坐标
    ///   ViewTableRecord.Target       —— WCS
    ///   ViewTableRecord.ViewDirection—— WCS
    ///   ViewTableRecord.ViewTwist    —— 弧度
    ///   Width / Height               —— 唯一决定缩放比例
    /// 因此本类只写 CenterPoint，Width/Height/Target/ViewDirection/ViewTwist 一个都不碰。
    ///
    /// 不调用 ZoomExtents / ZoomWindow / SendStringToExecute，不碰选择集、图层、UCS、SNAP/ORTHO/OSNAP。
    /// </summary>
    public static class ViewPanService
    {
        /// <summary>把当前视口平移到指定的 WCS 点（该点落在视口中心），缩放比例保持不变。</summary>
        public static void PanTo(Document document, Point3d worldPoint)
        {
            if (document == null)
            {
                return;
            }

            var editor = document.Editor;
            using (var view = editor.GetCurrentView())
            {
                var center = ComputeDcsCenter(view, worldPoint);
                view.CenterPoint = center;
                editor.SetCurrentView(view);
            }

            try
            {
                Application.UpdateScreen();
            }
            catch
            {
                // 刷新失败不影响定位结果。
            }
        }

        /// <summary>
        /// WCS → DCS 的变换，抽成纯静态方法便于单独核对数学。
        /// dcs2wcs = Rotation(-ViewTwist, ViewDirection, Target) * Displacement(Target) * PlaneToWorld(ViewDirection)
        /// </summary>
        public static Point2d ComputeDcsCenter(ViewTableRecord view, Point3d worldPoint)
        {
            if (view == null)
            {
                return new Point2d(worldPoint.X, worldPoint.Y);
            }

            try
            {
                var dcsToWcs =
                    Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
                    * Matrix3d.Displacement(view.Target - Point3d.Origin)
                    * Matrix3d.PlaneToWorld(view.ViewDirection);
                var dcsPoint = worldPoint.TransformBy(dcsToWcs.Inverse());
                return new Point2d(dcsPoint.X, dcsPoint.Y);
            }
            catch
            {
                // 非常规视图（极端参数）下退回直接使用 X/Y：俯视 P&ID 图两坐标本来就一致。
                return new Point2d(worldPoint.X, worldPoint.Y);
            }
        }

        /// <summary>当前视口的缩放比例参考值（视口高度，单位=图形单位）。仅用于诊断/自检输出。</summary>
        public static double GetCurrentViewHeight(Document document)
        {
            if (document == null)
            {
                return 0.0;
            }

            using (var view = document.Editor.GetCurrentView())
            {
                return view.Height;
            }
        }

        /// <summary>当前视口中心（DCS），仅用于诊断/自检输出。</summary>
        public static Point2d GetCurrentViewCenter(Document document)
        {
            if (document == null)
            {
                return Point2d.Origin;
            }

            using (var view = document.Editor.GetCurrentView())
            {
                return view.CenterPoint;
            }
        }
    }
}
