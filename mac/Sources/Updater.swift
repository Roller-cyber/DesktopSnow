import AppKit
import Foundation

struct UpdateInfo {
    let version: String
    let downloadUrl: String
    let sha256: String
    let releaseNotes: String
}

struct UpdateCheckResult {
    let hasSource: Bool
    let updateAvailable: Bool
    let errorMessage: String
    let info: UpdateInfo?
}

final class Updater {
    static let currentVersion = "1.3.5"
    // Can be replaced automatically during CI builds via GitHub Actions
    static let defaultUpdateSource = "Roller-cyber/DesktopSnow"

    static func resolveFeedUrl(_ source: String) -> String {
        let s = source.trimmingCharacters(in: .whitespacesAndNewlines)
        if s.isEmpty { return "" }

        let lower = s.lowercased()
        if lower.hasPrefix("https://") || lower.hasPrefix("http://127.0.0.1") || lower.hasPrefix("http://localhost") {
            let pattern = "^https?://github\\.com/([^/]+)/([^/]+?)(?:\\.git|/releases.*)?/?$"
            if let regex = try? NSRegularExpression(pattern: pattern, options: [.caseInsensitive]) {
                let ns = s as NSString
                if let m = regex.firstMatch(in: s, options: [], range: NSRange(location: 0, length: ns.length)),
                   m.numberOfRanges >= 3 {
                    let owner = ns.substring(with: m.range(at: 1))
                    let repo = ns.substring(with: m.range(at: 2))
                    return "https://api.github.com/repos/\(owner)/\(repo)/releases/latest"
                }
            }
            return s
        }

        let shortPattern = "^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"
        if let regex = try? NSRegularExpression(pattern: shortPattern, options: []) {
            let ns = s as NSString
            if regex.firstMatch(in: s, options: [], range: NSRange(location: 0, length: ns.length)) != nil {
                return "https://api.github.com/repos/\(s)/releases/latest"
            }
        }

        return ""
    }

    static func isSafeDownloadUrl(_ url: String) -> Bool {
        let lower = url.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        return lower.hasPrefix("https://") ||
               lower.hasPrefix("http://127.0.0.1") ||
               lower.hasPrefix("http://localhost")
    }

    static func compareVersions(_ a: String, _ b: String) -> Int {
        let pa = parseVersionParts(a)
        let pb = parseVersionParts(b)
        let len = max(pa.count, pb.count)
        for i in 0..<len {
            let va = i < pa.count ? pa[i] : 0
            let vb = i < pb.count ? pb[i] : 0
            if va < vb { return -1 }
            if va > vb { return 1 }
        }
        return 0
    }

    private static func parseVersionParts(_ v: String) -> [Int] {
        var clean = v.trimmingCharacters(in: .whitespacesAndNewlines)
        if clean.isEmpty { return [0] }
        if clean.lowercased().hasPrefix("v") {
            clean = String(clean.dropFirst())
        }
        if let dashIdx = clean.firstIndex(of: "-") {
            clean = String(clean[..<dashIdx])
        }
        let segs = clean.split(separator: ".")
        var parts: [Int] = []
        for seg in segs {
            parts.append(Int(seg) ?? 0)
        }
        return parts.isEmpty ? [0] : parts
    }

    static func checkForUpdate(source: String, completion: @escaping (UpdateCheckResult) -> Void) {
        let feedUrlString = resolveFeedUrl(source)
        guard !feedUrlString.isEmpty, let url = URL(string: feedUrlString) else {
            DispatchQueue.main.async {
                completion(UpdateCheckResult(
                    hasSource: false,
                    updateAvailable: false,
                    errorMessage: "Не задан корректный HTTPS-источник обновлений (GitHub user/repo или URL version.json).",
                    info: nil
                ))
            }
            return
        }

        fetchData(from: url) { data, error in
            if let error = error {
                DispatchQueue.main.async {
                    completion(UpdateCheckResult(
                        hasSource: true,
                        updateAvailable: false,
                        errorMessage: "Ошибка проверки: \(error)",
                        info: nil
                    ))
                }
                return
            }

            guard let data = data,
                  let obj = (try? JSONSerialization.jsonObject(with: data, options: [])) as? [String: Any],
                  var parsed = parseReleaseObject(obj) else {
                DispatchQueue.main.async {
                    completion(UpdateCheckResult(
                        hasSource: true,
                        updateAvailable: false,
                        errorMessage: "Не удалось найти архив DesktopSnow-macOS.zip в ответе сервера.",
                        info: nil
                    ))
                }
                return
            }

            guard isSafeDownloadUrl(parsed.downloadUrl) else {
                DispatchQueue.main.async {
                    completion(UpdateCheckResult(
                        hasSource: true,
                        updateAvailable: false,
                        errorMessage: "Небезопасный URL загрузки (требуется HTTPS).",
                        info: nil
                    ))
                }
                return
            }

            let finishCheck: (UpdateInfo) -> Void = { finalInfo in
                let isNewer = compareVersions(finalInfo.version, currentVersion) > 0
                DispatchQueue.main.async {
                    completion(UpdateCheckResult(
                        hasSource: true,
                        updateAvailable: isNewer,
                        errorMessage: "",
                        info: finalInfo
                    ))
                }
            }

            // If GitHub release provided SHA256SUMS.txt and JSON did not inline hash, fetch checksum
            if parsed.sha256.isEmpty,
               let sumsUrlStr = findGitHubAssetUrl(obj, fileName: "SHA256SUMS.txt"),
               isSafeDownloadUrl(sumsUrlStr),
               let sumsUrl = URL(string: sumsUrlStr) {
                fetchData(from: sumsUrl) { sumsData, _ in
                    if let sumsData = sumsData, let sumsText = String(data: sumsData, encoding: .utf8) {
                        let hash = extractSha256(from: sumsText, fileName: "DesktopSnow-macOS.zip")
                        if !hash.isEmpty {
                            parsed = UpdateInfo(
                                version: parsed.version,
                                downloadUrl: parsed.downloadUrl,
                                sha256: hash,
                                releaseNotes: parsed.releaseNotes
                            )
                        }
                    }
                    finishCheck(parsed)
                }
            } else {
                finishCheck(parsed)
            }
        }
    }

    static func parseReleaseObject(_ obj: [String: Any]) -> UpdateInfo? {
        // Format 1: Custom version.json
        if let ver = (obj["version"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines),
           !ver.isEmpty {
            let rawUrl = (obj["macUrl"] as? String) ?? (obj["macosUrl"] as? String) ?? ""
            let macUrl = rawUrl.trimmingCharacters(in: .whitespacesAndNewlines)
            if !macUrl.isEmpty {
                let rawSha = (obj["macSha256"] as? String) ?? (obj["macosSha256"] as? String) ?? ""
                let notes = (obj["notes"] as? String) ?? ""
                return UpdateInfo(
                    version: ver,
                    downloadUrl: macUrl,
                    sha256: rawSha.trimmingCharacters(in: .whitespacesAndNewlines),
                    releaseNotes: notes
                )
            }
        }

        // Format 2: GitHub Releases API JSON
        if let tag = (obj["tag_name"] as? String)?.trimmingCharacters(in: .whitespacesAndNewlines),
           !tag.isEmpty,
           let assetUrl = findGitHubAssetUrl(obj, fileName: "DesktopSnow-macOS.zip") {
            let notes = (obj["body"] as? String) ?? ""
            return UpdateInfo(
                version: tag,
                downloadUrl: assetUrl.trimmingCharacters(in: .whitespacesAndNewlines),
                sha256: "",
                releaseNotes: notes
            )
        }

        return nil
    }

    private static func findGitHubAssetUrl(_ obj: [String: Any], fileName: String) -> String? {
        guard let assets = obj["assets"] as? [[String: Any]] else { return nil }
        let targetLower = fileName.lowercased()
        for a in assets {
            if let name = (a["name"] as? String)?.lowercased(),
               name == targetLower,
               let dl = a["browser_download_url"] as? String {
                return dl
            }
        }
        for a in assets {
            if let dl = a["browser_download_url"] as? String,
               dl.lowercased().hasSuffix("/" + targetLower) {
                return dl
            }
        }
        for a in assets {
            if let dl = a["browser_download_url"] as? String,
               dl.lowercased().contains(targetLower) {
                return dl
            }
        }
        return nil
    }

    static func extractSha256(from sumsContent: String, fileName: String) -> String {
        let targetLower = fileName.lowercased()
        let lines = sumsContent.components(separatedBy: CharacterSet.newlines)
        let pattern = "^([0-9a-fA-F]{64})\\s+\\*?(.+)$"
        guard let regex = try? NSRegularExpression(pattern: pattern, options: []) else { return "" }

        for rawLine in lines {
            let line = rawLine.trimmingCharacters(in: .whitespacesAndNewlines)
            if line.isEmpty { continue }
            let ns = line as NSString
            if let m = regex.firstMatch(in: line, options: [], range: NSRange(location: 0, length: ns.length)),
               m.numberOfRanges >= 3 {
                let hash = ns.substring(with: m.range(at: 1)).lowercased()
                let name = ns.substring(with: m.range(at: 2)).trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
                if name.hasSuffix(targetLower) {
                    return hash
                }
            }
        }
        return ""
    }

    static func downloadVerifyAndStage(
        info: UpdateInfo,
        progress: ((Int) -> Void)?,
        completion: @escaping (ResultBox<URL>) -> Void
    ) {
        guard isSafeDownloadUrl(info.downloadUrl), let url = URL(string: info.downloadUrl) else {
            DispatchQueue.main.async {
                completion(.failure("Небезопасный или неверный URL загрузки обновления."))
            }
            return
        }

        guard canSelfUpdateCurrentBundle().ok else {
            let reason = canSelfUpdateCurrentBundle().reason
            DispatchQueue.main.async {
                completion(.failure(reason))
            }
            return
        }

        let stagingDir = FileManager.default.temporaryDirectory
            .appendingPathComponent("DesktopSnowUpdate-\(UUID().uuidString)", isDirectory: true)
        do {
            try FileManager.default.createDirectory(at: stagingDir, withIntermediateDirectories: true, attributes: nil)
        } catch {
            DispatchQueue.main.async {
                completion(.failure("Не удалось создать временную папку: \(error.localizedDescription)"))
            }
            return
        }

        let zipPath = stagingDir.appendingPathComponent("DesktopSnow-macOS.zip")
        let delegate = DownloadTaskDelegate(
            destinationUrl: zipPath,
            progress: progress,
            completion: { err in
                if let err = err {
                    try? FileManager.default.removeItem(at: stagingDir)
                    DispatchQueue.main.async {
                        completion(.failure("Ошибка скачивания: \(err)"))
                    }
                    return
                }

                // Run verification & extraction off main thread
                DispatchQueue.global(qos: .userInitiated).async {
                    if !info.sha256.isEmpty {
                        let actualHash = computeSha256(fileUrl: zipPath)
                        if actualHash.isEmpty || actualHash.lowercased() != info.sha256.lowercased() {
                            try? FileManager.default.removeItem(at: stagingDir)
                            DispatchQueue.main.async {
                                completion(.failure("Ошибка проверки контрольной суммы SHA-256 скачанного обновления."))
                            }
                            return
                        }
                    }

                    let extractDir = stagingDir.appendingPathComponent("unpacked", isDirectory: true)
                    do {
                        try FileManager.default.createDirectory(at: extractDir, withIntermediateDirectories: true, attributes: nil)
                    } catch {
                        try? FileManager.default.removeItem(at: stagingDir)
                        DispatchQueue.main.async {
                            completion(.failure("Не удалось подготовить папку распаковки: \(error.localizedDescription)"))
                        }
                        return
                    }

                    if !unzipWithDitto(zipUrl: zipPath, destDir: extractDir) {
                        try? FileManager.default.removeItem(at: stagingDir)
                        DispatchQueue.main.async {
                            completion(.failure("Не удалось распаковать архив обновления."))
                        }
                        return
                    }

                    guard let newAppUrl = findAppBundle(in: extractDir), isValidMacAppBundle(newAppUrl) else {
                        try? FileManager.default.removeItem(at: stagingDir)
                        DispatchQueue.main.async {
                            completion(.failure("В архиве не найден корректный пакет DesktopSnow.app."))
                        }
                        return
                    }

                    DispatchQueue.main.async {
                        completion(.success(newAppUrl))
                    }
                }
            }
        )

        var req = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 120)
        req.setValue("DesktopSnow/\(currentVersion)", forHTTPHeaderField: "User-Agent")

        let cfg = URLSessionConfiguration.ephemeral
        cfg.timeoutIntervalForRequest = 30
        cfg.timeoutIntervalForResource = 180
        let session = URLSession(configuration: cfg, delegate: delegate, delegateQueue: nil)
        delegate.session = session
        session.downloadTask(with: req).resume()
    }

    static func canSelfUpdateCurrentBundle() -> (ok: Bool, reason: String) {
        let bundleUrl = Bundle.main.bundleURL
        let path = bundleUrl.path
        if !path.hasSuffix(".app") {
            return (false, "Автообновление работает только при запуске из DesktopSnow.app.")
        }
        if path.contains("/AppTranslocation/") {
            return (false, "Переместите DesktopSnow.app в папку «Программы» (/Applications) и запустите оттуда — macOS блокирует обновление из временного контейнера загрузки.")
        }
        let parentDir = bundleUrl.deletingLastPathComponent().path
        if !FileManager.default.isWritableFile(atPath: parentDir) {
            return (false, "Нет прав на запись в папку \(parentDir). Переместите DesktopSnow.app в папку, доступную текущему пользователю.")
        }
        return (true, "")
    }

    static func launchApplyUpdateAndQuit(stagedAppUrl: URL) -> Bool {
        let currentBundle = Bundle.main.bundleURL
        let check = canSelfUpdateCurrentBundle()
        guard check.ok else { return false }

        let targetPath = currentBundle.path
        let sourcePath = stagedAppUrl.path
        // Clean up the staging folder parent containing unpacked/ and zip
        var stagingRoot = stagedAppUrl.deletingLastPathComponent()
        if stagingRoot.lastPathComponent == "unpacked" {
            stagingRoot = stagingRoot.deletingLastPathComponent()
        }
        let stagingPath = stagingRoot.path
        let backupPath = targetPath + ".old_backup_\(ProcessInfo.processInfo.processIdentifier)"
        let pid = ProcessInfo.processInfo.processIdentifier

        let qTarget = shellQuote(targetPath)
        let qSource = shellQuote(sourcePath)
        let qBackup = shellQuote(backupPath)
        let qStaging = shellQuote(stagingPath)

        // Wait up to ~20s for old PID to exit, swap .app cleanly, clean staging, then relaunch via LaunchServices
        let script = """
        i=0
        while kill -0 \(pid) 2>/dev/null && [ "$i" -lt 80 ]; do
            (sleep 0.25 2>/dev/null || sleep 1)
            i=$((i+1))
        done
        rm -rf \(qBackup) 2>/dev/null || true
        if [ -e \(qTarget) ]; then
            mv \(qTarget) \(qBackup) || exit 1
        fi
        if mv \(qSource) \(qTarget); then
            rm -rf \(qBackup) \(qStaging) 2>/dev/null || true
            open -n \(qTarget) --args --background
        else
            mv \(qBackup) \(qTarget) 2>/dev/null || true
            exit 1
        fi
        """

        let proc = Process()
        proc.launchPath = "/bin/sh"
        proc.arguments = ["-c", "nohup /bin/sh -c \(shellQuote(script)) >/dev/null 2>&1 &"]
        proc.standardInput = FileHandle.nullDevice
        proc.standardOutput = FileHandle.nullDevice
        proc.standardError = FileHandle.nullDevice
        do {
            try proc.run()
            proc.waitUntilExit()
            return proc.terminationStatus == 0
        } catch {
            return false
        }
    }

    // MARK: - Helpers

    private static func fetchData(from url: URL, completion: @escaping (Data?, String?) -> Void) {
        var req = URLRequest(url: url, cachePolicy: .reloadIgnoringLocalCacheData, timeoutInterval: 20)
        req.setValue("DesktopSnow/\(currentVersion)", forHTTPHeaderField: "User-Agent")
        req.setValue("application/vnd.github+json, application/json", forHTTPHeaderField: "Accept")

        let cfg = URLSessionConfiguration.ephemeral
        cfg.timeoutIntervalForRequest = 20
        let session = URLSession(configuration: cfg)
        let task = session.dataTask(with: req) { data, response, error in
            defer { session.finishTasksAndInvalidate() }
            if let error = error {
                completion(nil, error.localizedDescription)
                return
            }
            if let http = response as? HTTPURLResponse, http.statusCode < 200 || http.statusCode >= 300 {
                completion(nil, "HTTP \(http.statusCode)")
                return
            }
            guard let data = data, !data.isEmpty else {
                completion(nil, "Пустой ответ сервера")
                return
            }
            completion(data, nil)
        }
        task.resume()
    }

    static func computeSha256(fileUrl: URL) -> String {
        let proc = Process()
        proc.launchPath = "/usr/bin/shasum"
        proc.arguments = ["-a", "256", fileUrl.path]
        let out = Pipe()
        proc.standardOutput = out
        proc.standardError = FileHandle.nullDevice
        do {
            try proc.run()
        } catch {
            return ""
        }
        let data = out.fileHandleForReading.readDataToEndOfFile()
        proc.waitUntilExit()
        guard proc.terminationStatus == 0,
              let str = String(data: data, encoding: .utf8) else {
            return ""
        }
        let token = str.trimmingCharacters(in: .whitespacesAndNewlines)
            .components(separatedBy: CharacterSet.whitespaces)
            .first ?? ""
        return token.count == 64 ? token.lowercased() : ""
    }

    private static func unzipWithDitto(zipUrl: URL, destDir: URL) -> Bool {
        let proc = Process()
        proc.launchPath = "/usr/bin/ditto"
        proc.arguments = ["-xk", zipUrl.path, destDir.path]
        proc.standardOutput = FileHandle.nullDevice
        proc.standardError = FileHandle.nullDevice
        do {
            try proc.run()
            proc.waitUntilExit()
            return proc.terminationStatus == 0
        } catch {
            return false
        }
    }

    private static func findAppBundle(in dir: URL) -> URL? {
        let direct = dir.appendingPathComponent("DesktopSnow.app", isDirectory: true)
        if FileManager.default.fileExists(atPath: direct.path) {
            return direct
        }
        guard let enumerator = FileManager.default.enumerator(
            at: dir,
            includingPropertiesForKeys: [.isDirectoryKey],
            options: [.skipsHiddenFiles]
        ) else {
            return nil
        }
        while let item = enumerator.nextObject() as? URL {
            if item.lastPathComponent.lowercased() == "desktopsnow.app" {
                return item
            }
        }
        return nil
    }

    private static func isValidMacAppBundle(_ appUrl: URL) -> Bool {
        let exeUrl = appUrl.appendingPathComponent("Contents/MacOS/DesktopSnow")
        guard let data = try? Data(contentsOf: exeUrl, options: [.mappedIfSafe]), data.count >= 4096 else {
            return false
        }
        let magic = data.prefix(4).reduce(UInt32(0)) { ($0 << 8) | UInt32($1) }
        // Mach-O 32/64 (BE/LE) or Universal FAT binary (BE/LE)
        return magic == 0xFEEDFACE || magic == 0xFEEDFACF ||
               magic == 0xCEFAEDFE || magic == 0xCFFAEDFE ||
               magic == 0xCAFEBABE || magic == 0xBEBAFECA
    }

    private static func shellQuote(_ s: String) -> String {
        return "'" + s.replacingOccurrences(of: "'", with: "'\\''") + "'"
    }
}

enum ResultBox<T> {
    case success(T)
    case failure(String)
}

private final class DownloadTaskDelegate: NSObject, URLSessionDownloadDelegate {
    let destinationUrl: URL
    let progress: ((Int) -> Void)?
    let completion: (String?) -> Void
    weak var session: URLSession?
    private var completed = false

    init(destinationUrl: URL, progress: ((Int) -> Void)?, completion: @escaping (String?) -> Void) {
        self.destinationUrl = destinationUrl
        self.progress = progress
        self.completion = completion
    }

    func urlSession(
        _ session: URLSession,
        downloadTask: URLSessionDownloadTask,
        didWriteData bytesWritten: Int64,
        totalBytesWritten: Int64,
        totalBytesExpectedToWrite: Int64
    ) {
        guard totalBytesExpectedToWrite > 0 else { return }
        let pct = Int(min(100, max(0, (totalBytesWritten * 100) / totalBytesExpectedToWrite)))
        DispatchQueue.main.async {
            self.progress?(pct)
        }
    }

    func urlSession(_ session: URLSession, downloadTask: URLSessionDownloadTask, didFinishDownloadingTo location: URL) {
        if let http = downloadTask.response as? HTTPURLResponse, http.statusCode < 200 || http.statusCode >= 300 {
            finishWithError("HTTP \(http.statusCode)")
            return
        }
        do {
            try? FileManager.default.removeItem(at: destinationUrl)
            try FileManager.default.moveItem(at: location, to: destinationUrl)
            finishWithError(nil)
        } catch {
            finishWithError(error.localizedDescription)
        }
    }

    func urlSession(_ session: URLSession, task: URLSessionTask, didCompleteWithError error: Error?) {
        if let error = error {
            finishWithError(error.localizedDescription)
        } else if !completed {
            finishWithError("Загрузка прервалась")
        }
    }

    private func finishWithError(_ err: String?) {
        guard !completed else { return }
        completed = true
        session?.finishTasksAndInvalidate()
        completion(err)
    }
}
