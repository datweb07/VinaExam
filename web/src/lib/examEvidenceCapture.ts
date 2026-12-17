// Visual proctoring evidence capture engine:
// 1. ScreenShare mode: If student granted 1-time screen-share permission in the lobby,
//    captures a real live desktop/screen frame (640x360 JPEG) at the exact moment of any anomaly without prompting again.
// 2. InTabSnapshot mode (ZERO permission popup): Silently renders a crisp 640x360 JPEG visual evidence card
//    containing live exam state (question #, snippet, timer, answered progress, tab count, window state, event details).
// 3. Multi-tab detector: BroadcastChannel detects extra VinaExam tabs opened during an active attempt.

export interface ExamSnapshotContext {
  examTitle: string;
  eventLabel: string;
  details: string;
  questionIndex?: number;
  totalQuestions?: number;
  questionPreview?: string;
  answeredCount?: number;
  remainingSeconds?: number;
  openTabCount?: number;
}

export interface CapturedEvidenceSnapshot {
  snapshotDataUrl: string;
  captureMode: 'ScreenShare' | 'InTabSnapshot';
}

let activeScreenStream: MediaStream | null = null;
let hiddenVideoEl: HTMLVideoElement | null = null;

export function hasActiveScreenShare(): boolean {
  return Boolean(
    activeScreenStream &&
      activeScreenStream.getVideoTracks().some((t) => t.readyState === 'live')
  );
}

export async function requestPreExamScreenShare(): Promise<boolean> {
  if (typeof navigator === 'undefined' || !navigator.mediaDevices?.getDisplayMedia) {
    return false;
  }

  try {
    stopScreenShareProctoring();
    const stream = await navigator.mediaDevices.getDisplayMedia({
      video: {
        width: { ideal: 1280, max: 1920 },
        height: { ideal: 720, max: 1080 },
        frameRate: { ideal: 5, max: 15 },
      },
      audio: false,
    });

    activeScreenStream = stream;

    const video = document.createElement('video');
    video.srcObject = stream;
    video.muted = true;
    video.playsInline = true;
    await video.play().catch(() => undefined);
    hiddenVideoEl = video;

    const track = stream.getVideoTracks()[0];
    if (track) {
      track.addEventListener('ended', () => {
        stopScreenShareProctoring();
      });
    }

    return true;
  } catch {
    stopScreenShareProctoring();
    return false;
  }
}

export function stopScreenShareProctoring(): void {
  if (activeScreenStream) {
    for (const track of activeScreenStream.getTracks()) {
      try {
        track.stop();
      } catch {
        // ignore
      }
    }
    activeScreenStream = null;
  }
  if (hiddenVideoEl) {
    hiddenVideoEl.srcObject = null;
    hiddenVideoEl = null;
  }
}

function formatTimer(seconds?: number): string {
  if (seconds == null || !Number.isFinite(seconds)) return '--:--';
  const clamped = Math.max(0, Math.floor(seconds));
  const m = Math.floor(clamped / 60);
  const s = clamped % 60;
  return `${String(m).padStart(2, '0')}:${String(s).padStart(2, '0')}`;
}

function wrapCanvasText(
  ctx: CanvasRenderingContext2D,
  text: string,
  x: number,
  y: number,
  maxWidth: number,
  lineHeight: number,
  maxLines: number
): number {
  const words = text.replace(/\s+/g, ' ').trim().split(' ');
  let line = '';
  let linesDrawn = 0;

  for (let i = 0; i < words.length; i++) {
    const test = line ? `${line} ${words[i]}` : words[i];
    if (ctx.measureText(test).width > maxWidth && line) {
      linesDrawn++;
      if (linesDrawn >= maxLines) {
        ctx.fillText(`${line.slice(0, Math.max(0, line.length - 3))}...`, x, y);
        return y + lineHeight;
      }
      ctx.fillText(line, x, y);
      y += lineHeight;
      line = words[i];
    } else {
      line = test;
    }
  }
  if (line) {
    ctx.fillText(line, x, y);
    y += lineHeight;
  }
  return y;
}

/**
 * Captures a visual evidence snapshot (640x360 JPEG <= ~45KB).
 * Uses real desktop ScreenShare frame if active; otherwise silently renders
 * a rich in-tab visual snapshot with zero browser permission popups.
 */
export function captureEvidenceSnapshot(ctxInfo: ExamSnapshotContext): CapturedEvidenceSnapshot | null {
  if (typeof document === 'undefined') return null;

  const width = 640;
  const height = 360;
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');
  if (!ctx) return null;

  // Mode 1: Real full-screen frame from pre-exam ScreenShare stream
  if (hasActiveScreenShare() && hiddenVideoEl && hiddenVideoEl.readyState >= 2 && hiddenVideoEl.videoWidth > 0) {
    try {
      ctx.drawImage(hiddenVideoEl, 0, 0, width, height);
      // Add compact timestamp/event watermark bar at bottom
      ctx.fillStyle = 'rgba(15, 23, 42, 0.84)';
      ctx.fillRect(0, height - 34, width, 34);
      ctx.fillStyle = '#f8fafc';
      ctx.font = '600 12px Inter, system-ui, sans-serif';
      const stamp = new Date().toLocaleTimeString('vi-VN', { hour12: false });
      ctx.fillText(`Screen Proctoring • ${ctxInfo.eventLabel} • ${stamp}`, 12, height - 13);
      return {
        snapshotDataUrl: canvas.toDataURL('image/jpeg', 0.62),
        captureMode: 'ScreenShare',
      };
    } catch {
      // Fallback seamlessly to silent InTabSnapshot
    }
  }

  // Mode 2: Silent In-Tab Visual Snapshot (no permission dialog)
  ctx.fillStyle = '#0f172a';
  ctx.fillRect(0, 0, width, height);

  // Header alert bar
  ctx.fillStyle = '#991b1b';
  ctx.fillRect(0, 0, width, 46);
  ctx.fillStyle = '#ffffff';
  ctx.font = '700 15px Inter, system-ui, sans-serif';
  ctx.fillText(`SỰ KIỆN GIÁM SÁT: ${ctxInfo.eventLabel.toUpperCase()}`, 16, 28);

  const timeStr = new Date().toLocaleString('vi-VN', { hour12: false });
  ctx.font = '500 12px Inter, system-ui, sans-serif';
  ctx.fillStyle = '#fecaca';
  const timeWidth = ctx.measureText(timeStr).width;
  ctx.fillText(timeStr, width - timeWidth - 16, 28);

  // Exam title & metadata card
  ctx.fillStyle = '#1e293b';
  ctx.fillRect(16, 60, width - 32, 74);
  ctx.strokeStyle = '#334155';
  ctx.strokeRect(16, 60, width - 32, 74);

  ctx.fillStyle = '#94a3b8';
  ctx.font = '600 11px Inter, system-ui, sans-serif';
  ctx.fillText('KỲ THI & TRẠNG THÁI TẠI THỜI ĐIỂM KÍCH HOẠT', 28, 80);

  ctx.fillStyle = '#f8fafc';
  ctx.font = '700 14px Inter, system-ui, sans-serif';
  ctx.fillText((ctxInfo.examTitle || 'Bài thi trực tuyến').slice(0, 68), 28, 101);

  ctx.fillStyle = '#cbd5e1';
  ctx.font = '500 12px Inter, system-ui, sans-serif';
  const qLabel =
    ctxInfo.questionIndex != null && ctxInfo.totalQuestions != null
      ? `Câu ${ctxInfo.questionIndex + 1}/${ctxInfo.totalQuestions}`
      : 'Đang làm bài';
  const ansLabel =
    ctxInfo.answeredCount != null && ctxInfo.totalQuestions != null
      ? `Đã trả lời: ${ctxInfo.answeredCount}/${ctxInfo.totalQuestions}`
      : '';
  const tabsLabel = `Tab đang mở: ${ctxInfo.openTabCount ?? 1}`;
  const focusLabel = document.hidden ? 'Tab đang bị ẩn' : document.hasFocus() ? 'Đang tập trung' : 'Mất tiêu điểm cửa sổ';
  ctx.fillText(
    [qLabel, ansLabel, `Còn lại: ${formatTimer(ctxInfo.remainingSeconds)}`, tabsLabel].filter(Boolean).join('  •  '),
    28,
    122
  );

  // Event detail card
  ctx.fillStyle = '#1e293b';
  ctx.fillRect(16, 146, width - 32, 86);
  ctx.strokeStyle = '#475569';
  ctx.strokeRect(16, 146, width - 32, 86);

  ctx.fillStyle = '#fbbf24';
  ctx.font = '600 11px Inter, system-ui, sans-serif';
  ctx.fillText(`MÔ TẢ SỰ KIỆN (${focusLabel} • ${window.innerWidth}×${window.innerHeight})`, 28, 166);

  ctx.fillStyle = '#f1f5f9';
  ctx.font = '500 13px Inter, system-ui, sans-serif';
  wrapCanvasText(ctx, ctxInfo.details || ctxInfo.eventLabel, 28, 188, width - 56, 18, 2);

  // Current question snippet card
  ctx.fillStyle = '#111827';
  ctx.fillRect(16, 244, width - 32, 100);
  ctx.strokeStyle = '#334155';
  ctx.strokeRect(16, 244, width - 32, 100);

  ctx.fillStyle = '#94a3b8';
  ctx.font = '600 11px Inter, system-ui, sans-serif';
  ctx.fillText('NỘI DUNG CÂU HỎI HIỂN THỊ TRÊN MÀN HÌNH HỌC VIÊN', 28, 264);

  ctx.fillStyle = '#e2e8f0';
  ctx.font = '400 12px Inter, system-ui, sans-serif';
  const snippet = (ctxInfo.questionPreview || '(Không có nội dung câu hỏi)')
    .replace(/<[^>]+>/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
  wrapCanvasText(ctx, snippet, 28, 285, width - 56, 17, 3);

  return {
    snapshotDataUrl: canvas.toDataURL('image/jpeg', 0.65),
    captureMode: 'InTabSnapshot',
  };
}

/**
 * Monitors multiple open VinaExam browser tabs via BroadcastChannel during an exam attempt.
 * Returns a cleanup function and a getter for the current detected tab count.
 */
export function startExamTabBarMonitor(
  attemptId: string,
  onExtraTabDetected: (openTabsCount: number) => void
): { stop: () => void; getOpenTabCount: () => number } {
  if (typeof BroadcastChannel === 'undefined') {
    return { stop: () => undefined, getOpenTabCount: () => 1 };
  }

  const tabId = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
  const peerTabs = new Map<string, number>();
  const channel = new BroadcastChannel('vinaexam_exam_tabs');

  const prunePeers = () => {
    const cutoff = Date.now() - 12000;
    for (const [id, ts] of peerTabs.entries()) {
      if (ts < cutoff) peerTabs.delete(id);
    }
  };

  channel.onmessage = (ev: MessageEvent<{ type: string; tabId: string; attemptId?: string }>) => {
    const msg = ev.data;
    if (!msg || msg.tabId === tabId) return;

    if (msg.type === 'ping') {
      const wasNew = !peerTabs.has(msg.tabId);
      peerTabs.set(msg.tabId, Date.now());
      channel.postMessage({ type: 'pong', tabId, attemptId });
      if (wasNew) {
        prunePeers();
        onExtraTabDetected(peerTabs.size + 1);
      }
    } else if (msg.type === 'pong') {
      const wasNew = !peerTabs.has(msg.tabId);
      peerTabs.set(msg.tabId, Date.now());
      if (wasNew) {
        prunePeers();
        onExtraTabDetected(peerTabs.size + 1);
      }
    } else if (msg.type === 'bye') {
      peerTabs.delete(msg.tabId);
    }
  };

  const announce = () => {
    prunePeers();
    channel.postMessage({ type: 'ping', tabId, attemptId });
  };

  announce();
  const interval = window.setInterval(announce, 5000);

  return {
    getOpenTabCount: () => {
      prunePeers();
      return peerTabs.size + 1;
    },
    stop: () => {
      window.clearInterval(interval);
      try {
        channel.postMessage({ type: 'bye', tabId, attemptId });
        channel.close();
      } catch {
        // ignore
      }
    },
  };
}
