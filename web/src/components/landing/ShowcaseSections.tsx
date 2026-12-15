import { ArrowRight, BookOpenCheck, GraduationCap, ShieldCheck } from 'lucide-react';
import { m, useReducedMotion, useScroll, useTransform } from 'motion/react';
import { Link } from 'react-router-dom';
import { useRef } from 'react';
import { LANDING_MEDIA } from '../../config/landingFacts';
import { Button } from '../ui';
import { BackgroundImage } from './BackgroundImage';
import { DashboardPreview, ScrollStage } from './VisualPrimitives';
import { Reveal } from './Reveal';

export function ProductShowcase({ isEn }: { isEn: boolean }) {
  const reduced = useReducedMotion();
  return <ScrollStage className="landing-stage-light px-4" height="300vh">{(progress) => {
    const rotateX = useTransform(progress,[0,.55],[55,0]); const scale=useTransform(progress,[0,.7],[.75,1]); const y=useTransform(progress,[0,.7],[90,0]); const opacity=useTransform(progress,[.72,1],[1,.25]);
    return <div className="mx-auto w-full max-w-6xl py-16 text-center"><Reveal><p className="text-xs font-semibold uppercase tracking-[.16em] text-accent">{isEn?'A clearer view':'Toàn cảnh vận hành'}</p><h2 className="mx-auto mt-3 max-w-3xl text-3xl font-semibold sm:text-5xl">{isEn?'Your center, in one connected workspace':'Mọi hoạt động trung tâm trong một không gian kết nối'}</h2></Reveal><m.div style={reduced?undefined:{rotateX,scale,y,opacity,transformPerspective:1200}} className="mx-auto mt-12 max-w-5xl origin-center"><DashboardPreview isEn={isEn}/></m.div><div className="mx-auto mt-8 grid max-w-4xl gap-3 text-left sm:grid-cols-3">{[isEn?'Exams and grading':'Thi và chấm điểm',isEn?'Classes and attendance':'Lớp học và điểm danh',isEn?'Tuition tracking':'Theo dõi học phí'].map((x,i)=><m.div key={x} style={{opacity:useTransform(progress,[.18+i*.16,.32+i*.16],[0,1]),y:useTransform(progress,[.18+i*.16,.32+i*.16],[18,0])}} className="rounded-xl border border-border bg-bg p-4 text-sm text-fg-secondary shadow-popover"><span className="mr-2 text-neon-ink dark:text-neon">0{i+1}</span>{x}</m.div>)}</div></div>;
  }}</ScrollStage>;
}

const roles = [
  { media: LANDING_MEDIA.roleTeacher, icon: BookOpenCheck, titleVi:'Giáo viên', titleEn:'Teacher', pointsVi:['Tạo đề và tổ chức kỳ thi','Theo dõi tiến độ làm bài','Quản lý lớp và sổ điểm'], pointsEn:['Create and run exams','Track exam progress','Manage classes and grades'], href:'/login' },
  { media: LANDING_MEDIA.roleStudent, icon: GraduationCap, titleVi:'Học viên', titleEn:'Student', pointsVi:['Làm bài thi trực tuyến','Theo dõi lịch học và kết quả','Xem tài liệu lớp học'], pointsEn:['Take online exams','Track schedules and results','Access class materials'], href:'/login' },
  { media: LANDING_MEDIA.roleManager, icon: ShieldCheck, titleVi:'Quản lý trung tâm', titleEn:'Center manager', pointsVi:['Điều phối lớp học','Theo dõi vận hành trung tâm','Quản lý học phí'], pointsEn:['Coordinate classes','Oversee center operations','Manage tuition'], href:'/admin' },
];

export function RoleShowcase({ isEn, to }: { isEn:boolean; to:(path:string)=>string }) { return <section className="bg-bg px-4 py-20 sm:px-6"> <Reveal className="mx-auto mb-10 max-w-6xl"><h2 className="text-3xl font-semibold tracking-tight sm:text-4xl">{isEn?'Designed around every role':'Trải nghiệm phù hợp từng vai trò'}</h2></Reveal><div className="mx-auto max-w-6xl space-y-5">{roles.map((role,i)=>{const Icon=role.icon;return <article key={role.titleEn} className="sticky top-20 min-h-[430px] overflow-hidden rounded-3xl border border-white/10 bg-[#0A070A] shadow-2xl" style={{top:`${80+i*18}px`}}><BackgroundImage src={role.media.src} alt={isEn?role.media.altEn:role.media.altVi} width={role.media.width} height={role.media.height} className="absolute inset-0" overlayClassName="bg-gradient-to-r from-[#0A070A]/95 via-[#0A070A]/75 to-[#0A070A]/20"/><div className="relative z-10 flex min-h-[430px] max-w-2xl flex-col justify-center p-8 text-white sm:p-14"><Icon className="mb-5 h-8 w-8 text-neon"/><h3 className="text-3xl font-semibold sm:text-4xl">{isEn?role.titleEn:role.titleVi}</h3><ul className="my-6 space-y-2 text-white/80">{(isEn?role.pointsEn:role.pointsVi).map(p=><li key={p}>- {p}</li>)}</ul><Link to={to(role.href)} className="w-fit"><Button variant="secondary" rightIcon={<ArrowRight className="h-4 w-4"/>}>{isEn?'Explore workspace':'Khám phá không gian làm việc'}</Button></Link></div></article>})}</div></section> }

function GalleryTrack({ isEn, images, reverse = false }: { isEn: boolean; images: typeof galleryAssets; reverse?: boolean }) {
  const ref = useRef<HTMLDivElement>(null);
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start end', 'end start'] });
  const x = useTransform(scrollYProgress, [0, 1], reverse ? ['-5%', '5%'] : ['5%', '-5%']);
  const reduced = useReducedMotion();
  return <div ref={ref} className="overflow-hidden"><m.div style={reduced ? undefined : { x }} className="flex w-max gap-4 px-4">{images.map((im) => <img key={im.src} src={im.src} alt={isEn ? im.altEn : im.altVi} width={im.width} height={im.height} loading="lazy" decoding="async" className="h-40 w-64 rounded-2xl border border-white/10 object-cover transition-transform hover:scale-[1.03] sm:h-56 sm:w-80" onError={(e) => { e.currentTarget.className = 'h-40 w-64 rounded-2xl border border-white/10 bg-gradient-to-br from-blue-950 to-emerald-950 sm:h-56 sm:w-80'; }} />)}</m.div></div>;
}

const galleryAssets = [LANDING_MEDIA.gallery1, LANDING_MEDIA.gallery2, LANDING_MEDIA.gallery3, LANDING_MEDIA.gallery4];
export function GalleryBand({ isEn }: {isEn:boolean}) { return <section className="landing-stage-dark overflow-hidden py-16"><Reveal className="mx-auto max-w-6xl px-4 pb-8"><h2 className="text-3xl font-semibold">{isEn?'A closer look at learning':'Góc nhìn gần hơn về lớp học'}</h2></Reveal><GalleryTrack isEn={isEn} images={galleryAssets}/><div className="mt-4"><GalleryTrack isEn={isEn} images={[...galleryAssets].reverse()} reverse/></div></section> }

export function FinalCta({ isEn, to }: {isEn:boolean; to:(path:string)=>string}) { return <section className="landing-stage-dark px-4 py-20 sm:px-6 sm:py-24"><Reveal className="mx-auto max-w-5xl"><div className="landing-neon-border rounded-3xl border border-white/10 bg-white/[.04] p-8 text-center shadow-2xl backdrop-blur sm:p-14"><p className="text-sm font-semibold uppercase tracking-[.16em] text-neon">VinaExam</p><h2 className="mx-auto mt-3 max-w-3xl text-3xl font-semibold text-white sm:text-5xl">{isEn?'Bring your center into one workspace':'Đưa hoạt động trung tâm về một không gian thống nhất'}</h2><div className="mt-8 flex flex-wrap justify-center gap-3"><Link to={to('/signup')}><Button size="lg" variant="accent">{isEn?'Register your center':'Đăng ký trung tâm'}</Button></Link><Button size="lg" variant="secondary" onClick={() => window.dispatchEvent(new Event('vinaexam:open-contact'))}>{isEn?'Talk to us':'Liên hệ tư vấn'}</Button></div></div></Reveal></section> }

export default function ShowcaseSkeleton() { return <div aria-hidden="true" className="h-[70vh] animate-pulse bg-gradient-to-br from-slate-950 via-blue-950 to-emerald-950"/> }
