import React, { useEffect, useState } from 'react';
import { Camera, CheckCircle2, MapPin, Pause, Play, Send, ShieldCheck, Video } from 'lucide-react';
import { QurbaniRecord } from '../types/erp';
import { TactileButton } from './TactileButton';

interface QurbaniMediaViewerProps {
  record: QurbaniRecord;
  canSend?: boolean;
  onSendMedia?: (qurbaniId: string) => void;
}

const SCENE_CHAPTERS = [
  { label: '01 · Vekalet & Niyet Okunması', desc: 'Bağışçı ismi ve kurban türü sesli okunarak kayıt altına alındı.' },
  { label: '02 · İslami Usullere Göre Kesim', desc: 'Veteriner ve saha gözetmeni eşliğinde hijyenik kesim tamamlandı.' },
  { label: '03 · İhtiyaç Sahibi Ailelere Dağıtım', desc: 'Taze hisse payları bölge koordinasyon ekibiyle hanelere ulaştırıldı.' },
];

export const QurbaniMediaViewer: React.FC<QurbaniMediaViewerProps> = ({
  record,
  canSend = false,
  onSendMedia,
}) => {
  const [playing, setPlaying] = useState(false);
  const [chapterIdx, setChapterIdx] = useState(0);
  const [progress, setProgress] = useState(18);

  useEffect(() => {
    if (!playing) return;
    const timer = window.setInterval(() => {
      setProgress((prev) => {
        if (prev >= 100) {
          setPlaying(false);
          return 100;
        }
        const next = prev + 6;
        if (next > 66) setChapterIdx(2);
        else if (next > 33) setChapterIdx(1);
        else setChapterIdx(0);
        return next;
      });
    }, 350);
    return () => window.clearInterval(timer);
  }, [playing]);

  const currentChapter = SCENE_CHAPTERS[chapterIdx];
  const hasMedia = record.mediaStatus !== 'Bekleniyor';

  return (
    <div className="space-y-4">
      {/* Interactive Video Frame Preview */}
      <div className="rounded-[18px] overflow-hidden border border-black/[0.08] dark:border-white/[0.1] bg-[#14171F] text-white">
        <div className="relative p-5 min-h-[200px] flex flex-col justify-between bg-gradient-to-br from-[#0E2439] via-[#13324D] to-[#1D4E4F]">
          <div className="flex items-start justify-between gap-3">
            <div className="space-y-1">
              <div className="inline-flex items-center gap-1.5 text-ui-base font-semibold text-[#64D2FF]">
                <MapPin className="w-4 h-4 shrink-0" />
                <span>
                  {record.country} · {record.region}
                </span>
              </div>
              <div className="font-display text-ui-lg font-bold text-white leading-snug">
                {record.mediaTitle}
              </div>
            </div>
            <span className="font-mono-num text-ui-base font-semibold text-white/85 shrink-0">
              {record.mediaVideoDuration}
            </span>
          </div>

          <div className="my-4 p-4 rounded-[14px] bg-black/35 border border-white/15 space-y-2">
            <div className="flex items-center justify-between gap-2">
              <span className="text-ui-base font-semibold text-[#30D158]">
                {hasMedia ? currentChapter.label : 'Saha Kaydı Hazırlanıyor'}
              </span>
              <span className="font-mono-num text-ui-base text-white/75">
                {record.certificateNo}
              </span>
            </div>
            <p className="text-ui-base text-white/85">
              {hasMedia
                ? currentChapter.desc
                : 'Kesim tamamlandıktan sonra saha video ve fotoğrafları bu ekrana otomatik yüklenecektir.'}
            </p>
          </div>

          {hasMedia && (
            <div className="space-y-2.5">
              <div className="w-full h-2 rounded-full bg-white/20 overflow-hidden">
                <div
                  className="h-full rounded-full bg-[#30D158] transition-all duration-200"
                  style={{ width: `${progress}%` }}
                />
              </div>
              <div className="flex items-center justify-between gap-3">
                <button
                  type="button"
                  onClick={() => {
                    if (progress >= 100) setProgress(0);
                    setPlaying((p) => !p);
                  }}
                  className="ios-press inline-flex items-center gap-2 px-4 py-2 rounded-[10px] bg-white text-[#1C1C1E] font-semibold text-ui-base cursor-pointer"
                >
                  {playing ? <Pause className="w-4 h-4" /> : <Play className="w-4 h-4" />}
                  <span>{playing ? 'Duraklat' : 'Videoyu Oynat'}</span>
                </button>
                <span className="inline-flex items-center gap-1.5 text-ui-base text-white/85">
                  <Camera className="w-4 h-4" />
                  <span>{record.mediaPhotoCount} Saha Fotoğrafı</span>
                </span>
              </div>
            </div>
          )}
        </div>
      </div>

      {/* Photo Chapter Cards */}
      {hasMedia && (
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5">
          {SCENE_CHAPTERS.map((chap, idx) => (
            <button
              key={chap.label}
              type="button"
              onClick={() => {
                setChapterIdx(idx);
                setProgress(idx === 0 ? 18 : idx === 1 ? 52 : 88);
              }}
              className={`ios-press text-left p-3.5 rounded-[14px] border cursor-pointer ${
                chapterIdx === idx
                  ? 'bg-[#007AFF]/10 dark:bg-[#0A84FF]/20 border-[#007AFF] text-[#1C1C1E] dark:text-white'
                  : 'bg-white dark:bg-[#2C2C2E] border-black/[0.06] dark:border-white/[0.08] text-[#6E6E73] dark:text-[#AEAEB2]'
              }`}
            >
              <div className="flex items-center gap-2 font-semibold text-ui-base text-[#1C1C1E] dark:text-white">
                <Video className="w-4 h-4 text-[#007AFF] dark:text-[#0A84FF] shrink-0" />
                <span className="truncate">Kare 0{idx + 1}</span>
              </div>
              <div className="mt-1 text-ui-base truncate">{chap.label.replace(/^0\d · /, '')}</div>
            </button>
          ))}
        </div>
      )}

      {/* Certificate & Metadata */}
      <div className="rounded-[16px] bg-white dark:bg-[#2C2C2E] divide-y divide-black/[0.06] dark:divide-white/[0.08] text-ui-base">
        <div className="px-4 py-3 flex justify-between gap-2">
          <span className="text-[#6E6E73] dark:text-[#98989D]">Dönem & Tür</span>
          <span className="font-semibold text-[#1C1C1E] dark:text-white">
            {record.period} · {record.qurbaniType}
          </span>
        </div>
        <div className="px-4 py-3 flex justify-between gap-2">
          <span className="text-[#6E6E73] dark:text-[#98989D]">Hisse & Kesim Tarihi</span>
          <span className="font-mono-num text-[#1C1C1E] dark:text-white">
            {record.shares} Hisse · {record.slaughterDate}
          </span>
        </div>
        <div className="px-4 py-3 flex justify-between gap-2">
          <span className="text-[#6E6E73] dark:text-[#98989D]">Saha Ekibi</span>
          <span className="font-medium text-[#1C1C1E] dark:text-white text-right">
            {record.fieldTeam}
          </span>
        </div>
        <div className="px-4 py-3 flex justify-between gap-2">
          <span className="text-[#6E6E73] dark:text-[#98989D]">Bağışçı İletişim</span>
          <span className="font-mono-num text-[#1C1C1E] dark:text-white">{record.donorPhone}</span>
        </div>
      </div>

      {/* Send Action (Staff) or Delivery Receipt (Donor / Already Sent) */}
      {canSend && onSendMedia && (
        <div className="space-y-2.5">
          {record.mediaStatus === 'Gönderildi' ? (
            <div className="p-4 rounded-[14px] bg-[#34C759]/12 text-[#248A3D] dark:text-[#30D158] flex items-center gap-2.5 text-ui-base font-medium">
              <CheckCircle2 className="w-5 h-5 shrink-0" />
              <span>
                Video ve fotoğraflar bağışçıya ({record.donorPhone}) ve Üye Portalına iletildi
                {record.mediaSentAt ? ` (${record.mediaSentAt})` : ''}.
              </span>
            </div>
          ) : (
            <TactileButton
              variant="primary"
              size="lg"
              className="w-full"
              disabled={record.mediaStatus === 'Bekleniyor'}
              onClick={() => onSendMedia(record.id)}
            >
              <Send className="w-4 h-4" />
              <span>
                {record.mediaStatus === 'Bekleniyor'
                  ? 'Kesim & Medya Yüklemesi Bekleniyor'
                  : 'Bağışçıya Video & Görsel Gönder (WhatsApp + Portal)'}
              </span>
            </TactileButton>
          )}
        </div>
      )}

      {!canSend && record.mediaStatus === 'Gönderildi' && (
        <div className="p-4 rounded-[14px] bg-[#007AFF]/10 dark:bg-[#0A84FF]/18 text-[#0066D6] dark:text-[#409CFF] flex items-center gap-2.5 text-ui-base font-medium">
          <ShieldCheck className="w-5 h-5 shrink-0" />
          <span>
            Kesim sertifikası ({record.certificateNo}) ve saha videosu doğrulandı · {record.mediaSentAt}
          </span>
        </div>
      )}
    </div>
  );
};
