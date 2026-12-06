import React, { useEffect, useState } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { ArrowLeft, Star, MapPin, Award, Calendar, CheckCircle2 } from 'lucide-react';
import { trainerService, type TrainerItem, type TrainerAvailabilityItem } from '../../services/trainer.service';
import { ptApi } from '../../api/ptApi';
import { reviewsApi, type ApiReviewDto } from '../../api/reviewsApi';
import { AvailabilityGrid } from '../../components/AvailabilityGrid';
import { Badge, Modal, Stars } from '../../components/ui';
import { useApp } from '../../store/AppContext';
import { fmtDate } from '../../utils';

export const TrainerDetailPage: React.FC = () => {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { user, toast } = useApp();

  const [trainer, setTrainer] = useState<TrainerItem | null>(null);
  const [availabilities, setAvailabilities] = useState<TrainerAvailabilityItem[]>([]);
  const [reviews, setReviews] = useState<ApiReviewDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [selectedSlot, setSelectedSlot] = useState<TrainerAvailabilityItem | null>(null);
  const [note, setNote] = useState('');
  const [bookingLoading, setBookingLoading] = useState(false);

  useEffect(() => {
    if (id) {
      loadTrainerData(id);
    }
  }, [id]);

  const loadTrainerData = async (trainerId: string) => {
    try {
      setLoading(true);
      const [data, slots, revSummary] = await Promise.all([
        trainerService.getTrainerById(trainerId),
        trainerService.getAvailability(trainerId),
        reviewsApi.getTrainerReviews(trainerId).catch(() => null),
      ]);
      setTrainer(data);
      setAvailabilities(slots);
      setReviews(revSummary?.reviews ?? []);
    } catch (err) {
      toast((err as Error).message || 'Không tải được thông tin huấn luyện viên', 'error');
    } finally {
      setLoading(false);
    }
  };

  const handleConfirmBook = async () => {
    if (!selectedSlot || !trainer) return;

    if (!user) {
      toast('Vui lòng đăng nhập để đặt lịch tập.', 'warning');
      navigate('/login');
      return;
    }

    try {
      setBookingLoading(true);
      await ptApi.bookPt({ availabilityId: selectedSlot.id, note: note.trim() || undefined });
      toast(`Đặt lịch PT với ${trainer.fullName} thành công! Lịch tập đang chờ HLV xác nhận.`);
      setSelectedSlot(null);
      setNote('');
      setAvailabilities((prev) =>
        prev.map((s) => (s.id === selectedSlot.id ? { ...s, isBooked: true } : s))
      );
    } catch (err: unknown) {
      toast((err as Error).message || 'Lỗi khi đặt lịch', 'error');
    } finally {
      setBookingLoading(false);
    }
  };

  if (loading) {
    return (
      <div className="card text-center" style={{ padding: 48 }}>
        <p className="muted">Đang tải thông tin huấn luyện viên...</p>
      </div>
    );
  }

  if (!trainer) {
    return (
      <div className="card text-center" style={{ padding: 48 }}>
        <h3>Không tìm thấy huấn luyện viên</h3>
        <button className="btn mt16" onClick={() => navigate('/trainers')}>
          <ArrowLeft size={16} /> Quay lại danh sách
        </button>
      </div>
    );
  }

  return (
    <>
      <button className="btn ghost sm mb16" onClick={() => navigate('/trainers')} style={{ gap: 6 }}>
        <ArrowLeft size={16} /> Quay lại danh sách HLV
      </button>

      {/* HEADER HỒ SƠ HLV */}
      <div className="card mb24" style={{ padding: 24 }}>
        <div className="row wrap between" style={{ alignItems: 'flex-start', gap: 20 }}>
          <div className="row" style={{ gap: 20 }}>
            <div
              style={{
                width: 80,
                height: 80,
                borderRadius: '50%',
                background: 'linear-gradient(135deg, var(--primary), #a78bfa)',
                color: '#fff',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                fontSize: 32,
                fontWeight: 800,
              }}
            >
              {trainer.fullName.slice(0, 1).toUpperCase()}
            </div>

            <div>
              <div className="row" style={{ gap: 10 }}>
                <h1 style={{ fontSize: 24 }}>{trainer.fullName}</h1>
                <div className="row" style={{ gap: 4, background: 'rgba(255,176,32,0.12)', padding: '4px 10px', borderRadius: 999 }}>
                  <Star size={16} color="#f59e0b" fill="#f59e0b" />
                  <span className="bold" style={{ color: '#d97706' }}>{trainer.averageRating.toFixed(1)}</span>
                  <span className="small dim">({trainer.reviewCount} đánh giá)</span>
                </div>
              </div>

              <div className="row wrap muted mt8" style={{ gap: 16 }}>
                <div className="row" style={{ gap: 4 }}>
                  <MapPin size={15} /> <span>{trainer.branchName || 'Chi nhánh DFGym'}</span>
                </div>
                <div className="row" style={{ gap: 4 }}>
                  <Award size={15} color="var(--primary)" /> <span>{trainer.experienceYears} năm kinh nghiệm</span>
                </div>
              </div>

              {trainer.specialty && (
                <div className="row wrap mt12" style={{ gap: 6 }}>
                  {trainer.specialty.split(',').map((s, idx) => (
                    <Badge key={idx} color="purple">
                      {s.trim()}
                    </Badge>
                  ))}
                </div>
              )}
              {trainer.certifications && (
                <div className="row wrap mt8" style={{ gap: 6 }}>
                  {trainer.certifications.split(',').filter((x) => x.trim()).map((c, idx) => (
                    <Badge key={idx} color="blue" plain>
                      🏅 {c.trim()}
                    </Badge>
                  ))}
                </div>
              )}
            </div>
          </div>
        </div>

        {trainer.bio && (
          <div className="mt20 pt16" style={{ borderTop: '1px solid var(--border)' }}>
            <h3 style={{ fontSize: 15 }} className="mb6">Giới thiệu & Chuyên môn:</h3>
            <p className="muted" style={{ lineHeight: 1.6 }}>{trainer.bio}</p>
          </div>
        )}
      </div>

      {/* LỊCH RẢNH ĐẶT LỚP */}
      <div className="card mb24" style={{ padding: 20 }}>
        <div className="card-head between mb16">
          <div>
            <h2><Calendar size={18} /> Khung giờ nhận học viên PT 1-kèm-1</h2>
            <p className="small muted">Chọn khung giờ rảnh phù hợp để đặt lịch tập luyện với huấn luyện viên</p>
          </div>
        </div>

        <AvailabilityGrid
          availabilities={availabilities}
          onBookSlot={(slot) => setSelectedSlot(slot)}
          isOwner={false}
        />
      </div>

      {/* ĐÁNH GIÁ TỪ HỌC VIÊN */}
      <div className="card mb24" style={{ padding: 20 }}>
        <div className="card-head between mb16">
          <div>
            <h2><Star size={18} color="#f59e0b" /> Đánh giá từ học viên ({reviews.length})</h2>
            <p className="small muted">Nhận xét thực tế từ các hội viên đã tham gia tập cùng HLV</p>
          </div>
        </div>
        {reviews.length === 0 ? (
          <div className="small muted">Chưa có đánh giá nào cho huấn luyện viên này.</div>
        ) : (
          <div className="col" style={{ gap: 12 }}>
            {reviews.map((r) => (
              <div key={r.id} className="list-item" style={{ alignItems: 'flex-start' }}>
                <div className="grow">
                  <div className="row wrap" style={{ gap: 8 }}>
                    <b>{r.memberName || 'Hội viên'}</b>
                    <Stars value={r.rating} size={13} />
                    <span className="small dim">{fmtDate(r.createdAt)}</span>
                  </div>
                  {r.comment && <div className="small muted mt4">{r.comment}</div>}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>

      {/* MODAL XÁC NHẬN ĐẶT LỊCH */}
      {selectedSlot && (
        <Modal
          title="Xác nhận đặt lịch PT 1-kèm-1"
          onClose={() => setSelectedSlot(null)}
          footer={
            <div className="row" style={{ gap: 8, justifyContent: 'flex-end' }}>
              <button className="btn" onClick={() => setSelectedSlot(null)}>Hủy</button>
              <button className="btn primary" onClick={handleConfirmBook} disabled={bookingLoading}>
                {bookingLoading ? 'Đang gửi...' : 'Xác nhận đặt lịch'}
              </button>
            </div>
          }
        >
          <div className="col" style={{ gap: 14 }}>
            <div className="card" style={{ padding: 14, background: 'var(--surface-2)' }}>
              <div><b>Huấn luyện viên:</b> {trainer.fullName}</div>
              <div className="mt4"><b>Chi nhánh:</b> {trainer.branchName}</div>
              <div className="mt4">
                <b>Thời gian tập:</b> {new Date(selectedSlot.startAt).toLocaleString('vi-VN')}
              </div>
            </div>

            <div className="field">
              <label>Ghi chú mục tiêu tập luyện (tùy chọn)</label>
              <textarea
                className="input"
                rows={3}
                placeholder="VD: Muốn tập trung giảm mỡ bụng, siết cơ vai, tiền sử đau lưng..."
                value={note}
                onChange={(e) => setNote(e.target.value)}
              />
            </div>

            <div className="small muted row" style={{ gap: 6 }}>
              <CheckCircle2 size={16} color="var(--green)" />
              Buổi tập sẽ được tính vào số buổi PT khả dụng trong gói tập của bạn.
            </div>
          </div>
        </Modal>
      )}
    </>
  );
};
