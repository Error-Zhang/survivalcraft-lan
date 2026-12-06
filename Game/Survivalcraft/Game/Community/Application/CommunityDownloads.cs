using System.Globalization;
using Engine;

namespace Game.Community.Application {
    internal sealed class CommunityDownloads(CommunityHttpDownloader downloader, IDownloadFeedbackReporter feedbackReporter) {
        internal static CommunityDownloads Default { get; } =
            new(TransferManager.CommunityHttpDownloader, TransferManager.CommunityDownloadFeedbackClient);

        /// <summary>
        /// 执行队列项的下载和导入，保存导入结果后发送下载反馈。
        /// </summary>
        internal async Task<CommunityFileDownloadResult> ExecuteAsync(CommunityDownloadQueueItem item,
            CancellationToken cancellationToken,
            IProgress<DownloadProgress> byteProgress,
            Action onImportStarting,
            Action onImportCompleted = null) {
            if (item == null) {
                throw new ArgumentNullException(nameof(item));
            }
            MemoryStream stream;
            try {
                stream = await downloader.DownloadToMemoryAsync(item.Url, item.TempFilePath, cancellationToken, byteProgress);
            }
            // 与全项目契约一致：仅当队列 CT 确实请求取消时才按取消处理，
            // 网络超时抛出的 OCE（CT 未取消）由下方 OCE catch 映射为网络错误文案。
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                return CreateCancellationResult(item);
            }
            catch (OperationCanceledException) {
                // 读空闲超时抛 CommunityReadIdleTimeoutException（OCE 子类，见 CommunityHttpDownloader），
                // 其消息对用户毫无意义且 CT 并未请求取消。将此类超时映射为清晰的网络错误文案
                //（用户取消已由上方 catch 按取消处理）。
                return new CommunityFileDownloadResult {
                    FileName = item.FileName, DownloadFailed = true, Error = LanguageControl.Get("DownloadFlowManager", "NetworkError")
                };
            }
            catch (Exception ex) {
                return new CommunityFileDownloadResult { FileName = item.FileName, DownloadFailed = true, Error = ex.Message };
            }
            try {
                using (stream) {
                    cancellationToken.ThrowIfCancellationRequested();
                    onImportStarting?.Invoke();
                    ExternalContentPreparation preparation = new() {
                        Type = item.Type,
                        FileName = item.FileName,
                        ExistingModPackageName = item.ReplaceExistingModPackageName,
                        ExistingModPath = item.ReplaceExistingModPath,
                        ExistingEntryFilePath = item.OverwriteExistingFilePath
                    };
                    cancellationToken.ThrowIfCancellationRequested();
                    string importedName = ExternalContentManager.ImportPreparedExternalContent(stream, preparation, true);
                    // 导入成功的瞬间即通知落盘「已导入」标记（此刻仍是后台线程）：
                    // 若等 Update 收尾才落盘，收尾前进程死亡会让恢复流程把已导入项
                    // 当 Paused 再次导入（重复导入同一世界/家具包/模组）。
                    // 吞异常：回调只做落盘，异常不得把已成功的导入翻转成失败结果。
                    try {
                        onImportCompleted?.Invoke();
                    }
                    catch (Exception ex) {
                        Log.Error(
                            string.Format(
                                CultureInfo.InvariantCulture,
                                LanguageControl.Get("DownloadFlowManager", "ImportCompletedCallbackFaulted"),
                                ex.Message
                            )
                        );
                    }
                    // 反馈是导入成功后的上报：若在此传队列 CT，用户在反馈请求在途时暂停/取消
                    // 会把已成功导入的项误标 Paused/Canceled。反馈不受队列取消影响。
                    await feedbackReporter.ReportAsync(item.FeedbackInfo, CancellationToken.None);
                    return new CommunityFileDownloadResult {
                        FileName = item.FileName,
                        ImportedName = importedName,
                        Type = item.Type,
                        PostId = item.FeedbackInfo?.PostId ?? 0,
                        RequiresRestart = item.RequiresRestart
                    };
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                return CreateCancellationResult(item);
            }
            catch (FileAlreadyExistsException ex) {
                // 引擎导入冲突以类型化异常携带既有路径，进结果供覆盖确认流程使用；
                // 不落通用 catch 嗅探错误文本。
                return new CommunityFileDownloadResult { FileName = item.FileName, ExistingFilePath = ex.Path, Error = ex.Message };
            }
            catch (InvalidScmodArchiveException) {
                // 归档结构无效（G2 类型化分类）：坏包按失败计、展示统一文案；
                // 分类只看异常类型，不再嗅探消息文本。
                return new CommunityFileDownloadResult {
                    FileName = item.FileName,
                    DownloadFailed = CommunityFileTypes.IsModLike(item.Type),
                    Error = ScmodArchiveReader.InvalidArchiveFriendlyMessage
                };
            }
            catch (Exception ex) {
                return new CommunityFileDownloadResult { FileName = item.FileName, DownloadFailed = false, Error = ex.Message };
            }
        }

        static CommunityFileDownloadResult CreateCancellationResult(CommunityDownloadQueueItem item) => new() {
            FileName = item.FileName, Paused = item.PauseRequested, Canceled = !item.PauseRequested
        };
    }
}
