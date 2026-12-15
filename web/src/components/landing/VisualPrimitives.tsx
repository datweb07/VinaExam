import { m, useInView, useMotionValue, useReducedMotion, useScroll, useSpring, useTransform } from 'motion/react';
import { useEffect, useRef, type ReactNode } from 'react';
import { cn } from '../../lib/cn';
import { LANDING_MEDIA } from '../../config/landingFacts';
import { useState } from 'react';

export function Tilt3D({ children, className, intensity = 8 }: { children: ReactNode; className?: string; intensity?: number }) {
  const ref = useRef<HTMLDivElement>(null); const rx = useSpring(useMotionValue(0), { stiffness: 180, damping: 22 }); const ry = useSpring(useMotionValue(0), { stiffness: 180, damping: 22 }); const reduced = useReducedMotion();
  const move = (e: React.PointerEvent<HTMLDivElement>) => { if (reduced || matchMedia('(pointer: coarse)').matches || !ref.current) return; const r = ref.current.getBoundingClientRect(); rx.set(((e.clientY-r.top)/r.height-.5)*-intensity); ry.set(((e.clientX-r.left)/r.width-.5)*intensity); };
  const reset = () => { rx.set(0); ry.set(0); };
  return <m.div ref={ref} onPointerMove={move} onPointerLeave={reset} style={{ rotateX: rx, rotateY: ry, transformPerspective: 1000 }} className={cn('relative transform-gpu', className)}>{children}<div aria-hidden="true" className="pointer-events-none absolute inset-0 rounded-[inherit] bg-[radial-gradient(circle_at_30%_20%,rgba(255,255,255,.16),transparent_40%)]" /></m.div>;
}

export function ScrollStage({ children, className, height = '300vh' }: { children: (progress: ReturnType<typeof useScroll>['scrollYProgress']) => ReactNode; className?: string; height?: string }) {
  const ref = useRef<HTMLDivElement>(null); const { scrollYProgress } = useScroll({ target: ref, offset: ['start start', 'end end'] }); const reduced = useReducedMotion();
  return <section ref={ref} className={cn('landing-scroll-stage relative', reduced && 'min-h-0', className)} style={{ height: reduced ? 'auto' : height }}><div className={cn('sticky top-0 flex min-h-screen items-center justify-center overflow-visible max-md:static max-md:min-h-0', reduced && 'static min-h-0')}>{children(scrollYProgress)}</div></section>;
}

export function Parallax({ src, alt, width, height, className }: { src: string; alt: string; width: number; height: number; className?: string }) {
  const ref = useRef<HTMLDivElement>(null); const { scrollYProgress } = useScroll({ target: ref, offset: ['start end', 'end start'] }); const y = useTransform(scrollYProgress, [0,1], ['-3%','3%']); const reduced = useReducedMotion();
  return <div ref={ref} className={cn('absolute inset-0 overflow-hidden', className)} aria-hidden="true"><m.img src={src} alt={alt} width={width} height={height} loading="lazy" decoding="async" style={reduced ? undefined : { y, scale: 1.06 }} className="h-full w-full object-cover" /></div>;
}

export function GradientOrbs() { const ref = useRef<HTMLDivElement>(null); const active = useInView(ref); const reduced = useReducedMotion(); return <div ref={ref} aria-hidden="true" className="pointer-events-none absolute inset-0 overflow-hidden">{!reduced && active && <><m.span animate={{ x:[0,28,0], y:[0,-18,0] }} transition={{ duration:16, repeat:Infinity }} className="landing-orb left-[8%] top-[12%] h-56 w-56 bg-blue-600/30"/><m.span animate={{ x:[0,-20,0], y:[0,22,0] }} transition={{ duration:19, repeat:Infinity }} className="landing-orb right-[12%] top-[28%] h-48 w-48 bg-neon/20"/></>}</div>; }

export function Marquee({ children, reverse = false, className }: { children: ReactNode; reverse?: boolean; className?: string }) { const ref=useRef<HTMLDivElement>(null); const active=useInView(ref); const reduced=useReducedMotion(); const paused=useRef(false); useEffect(()=>{const update=()=>{paused.current=document.hidden}; document.addEventListener('visibilitychange',update); return ()=>document.removeEventListener('visibilitychange',update)},[]); return <div ref={ref} className={cn('overflow-hidden',className)}><m.div animate={active&&!reduced&&!paused.current?{x:reverse?['-50%','0%']:['0%','-50%']}:undefined} transition={{duration:32,repeat:Infinity,ease:'linear'}} className="flex w-max gap-4 hover:[animation-play-state:paused]">{children}{children}</m.div></div>; }

export function DashboardPreview({ isEn = false }: { isEn?: boolean }) {
  const mdata = LANDING_MEDIA.dashboardPreview;
  const [failed, setFailed] = useState(false);
  return <div className="overflow-hidden rounded-2xl border border-white/15 bg-[#12131a] text-left shadow-[0_35px_100px_rgba(0,0,0,.55)]">
    <div className="flex h-9 items-center gap-1.5 border-b border-white/10 px-4"><i className="h-2.5 w-2.5 rounded-full bg-red-400"/><i className="h-2.5 w-2.5 rounded-full bg-yellow-300"/><i className="h-2.5 w-2.5 rounded-full bg-neon"/><span className="ml-3 text-xs text-white/55">VinaExam · Workspace</span></div>
    <div className="relative aspect-[16/10] overflow-hidden bg-[radial-gradient(ellipse_at_80%_20%,rgba(61,255,138,.12),transparent_40%),linear-gradient(135deg,#101a2b,#11131b_55%,#0b241c)]">
      {!failed ? <img src={mdata.src} alt={isEn ? mdata.altEn : mdata.altVi} width={mdata.width} height={mdata.height} loading="lazy" decoding="async" onError={() => setFailed(true)} className="absolute inset-0 h-full w-full object-cover"/> : <div className="absolute inset-0 grid grid-cols-[22%_1fr] text-white/80">
        <aside className="border-r border-white/10 bg-black/15 p-[5%]"><div className="mb-[22%] flex items-center gap-2 text-[clamp(7px,1vw,13px)] font-semibold text-white"><span className="h-3 w-3 rounded bg-neon/80"/>VinaExam</div>{(isEn?['Overview','Exams','Classes','Tuition']:['Tổng quan','Kỳ thi','Lớp học','Học phí']).map((label,i)=><div key={label} className={`mb-2 rounded px-2 py-1.5 text-[clamp(6px,.8vw,11px)] ${i===0?'bg-blue-500/20 text-white':'text-white/45'}`}>{label}</div>)}</aside>
        <div className="min-w-0 p-[4%]"><div className="mb-[3%] flex items-center justify-between"><div><div className="text-[clamp(7px,1vw,14px)] font-semibold text-white">{isEn?'Center overview':'Tổng quan trung tâm'}</div><div className="mt-1 text-[clamp(6px,.7vw,10px)] text-white/40">{isEn?'Your workspace at a glance':'Không gian vận hành của bạn'}</div></div><span className="rounded-full border border-white/10 px-2 py-1 text-[clamp(6px,.7vw,10px)] text-neon">{isEn?'Workspace':'Trung tâm'}</span></div>
          <div className="mb-[3%] grid grid-cols-3 gap-[2%]">{[0,1,2].map(i=><div key={i} className="rounded-lg border border-white/10 bg-white/[.045] p-[8%]"><div className="mb-2 h-1.5 w-2/3 rounded bg-white/20"/><div className={`h-2 w-1/2 rounded ${i===1?'bg-neon/70':'bg-blue-400/70'}`}/></div>)}</div>
          <div className="grid h-[56%] grid-cols-[1.4fr_1fr] gap-[2%]"><div className="relative overflow-hidden rounded-lg border border-white/10 bg-white/[.035] p-[4%]"><div className="mb-[5%] h-1.5 w-1/3 rounded bg-white/25"/><div className="absolute inset-x-[5%] bottom-[8%] top-[25%] flex items-end gap-[3%]">{[30,48,38,68,52,78,60,88,70,96,76,84].map((h,i)=><i key={i} style={{height:`${h}%`}} className={`w-full rounded-t-sm ${i===9?'bg-neon/75':'bg-blue-400/50'}`}/>)}</div></div><div className="flex flex-col justify-between rounded-lg border border-white/10 bg-white/[.035] p-[5%]">{[0,1,2].map(i=><div key={i} className="flex items-center gap-2"><i className={`h-2 w-2 rounded-full ${i===1?'bg-neon':'bg-blue-400'}`}/><span className="h-1.5 flex-1 rounded bg-white/20"/></div>)}</div></div>
        </div>
      </div>}
    </div>
  </div>;
}
