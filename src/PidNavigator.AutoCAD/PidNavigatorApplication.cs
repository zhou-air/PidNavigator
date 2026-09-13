using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;

namespace PidNavigator.AutoCAD
{
    /// <summary>
    /// 插件入口。只做两件事：
    /// 1. 监听文档切换（切换/新建图纸后按需重扫）；
    /// 2. 监听当前数据库的增删改，把索引标记为"可能过期"。
    /// 不做实时索引、不做增量更新——按需求，V0.1 由用户点「重新扫描」。
    /// </summary>
    public sealed class PidNavigatorApplication : IExtensionApplication
    {
        private Database _watchedDatabase;
        private bool _watching;

        public void Initialize()
        {
            // 插件入口绝不能把宿主拖崩：任何异常都吞掉并记一处提示。
            try
            {
                var documents = Application.DocumentManager;
                if (documents == null)
                {
                    return;
                }

                documents.DocumentActivated += OnDocumentActivated;
                AttachDatabaseWatcher(documents.MdiActiveDocument);
            }
            catch
            {
                // Initialize 失败只影响自动刷新与过期提示，不影响 PIDNAV 面板可用。
            }
        }

        public void Terminate()
        {
            try
            {
                var documents = Application.DocumentManager;
                if (documents != null)
                {
                    documents.DocumentActivated -= OnDocumentActivated;
                }

                DetachDatabaseWatcher();
            }
            catch
            {
            }
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            var document = e == null ? null : e.Document;
            AttachDatabaseWatcher(document);
            PidNavigatorPalette.OnDocumentActivated();
        }

        private void AttachDatabaseWatcher(Document document)
        {
            DetachDatabaseWatcher();
            if (document == null)
            {
                return;
            }

            try
            {
                _watchedDatabase = document.Database;
                _watchedDatabase.ObjectAppended += OnDatabaseChanged;
                _watchedDatabase.ObjectModified += OnDatabaseChanged;
                _watchedDatabase.ObjectErased += OnDatabaseChanged;
                _watching = true;
            }
            catch
            {
                _watchedDatabase = null;
                _watching = false;
            }
        }

        private void DetachDatabaseWatcher()
        {
            if (!_watching || _watchedDatabase == null)
            {
                _watching = false;
                _watchedDatabase = null;
                return;
            }

            try
            {
                _watchedDatabase.ObjectAppended -= OnDatabaseChanged;
                _watchedDatabase.ObjectModified -= OnDatabaseChanged;
                _watchedDatabase.ObjectErased -= OnDatabaseChanged;
            }
            catch
            {
                // 数据库已关闭时解绑可能失败，忽略即可。
            }

            _watching = false;
            _watchedDatabase = null;
        }

        private void OnDatabaseChanged(object sender, EventArgs e)
        {
            PidNavigatorPalette.OnDocumentModified();
        }
    }
}
