import React, { useEffect, useState, useRef } from "react";
import { Link } from "react-router-dom";
import { useAuth } from "../context/AuthContext";
import { useLanguage } from "../context/LanguageContext";
import {
  GraduationCap,
  Building2,
  Phone,
  MessageCircle,
  MapPin,
  HeartPulse,
  Activity,
  Microscope,
  Stethoscope,
  ClipboardList,
  Globe,
  LayoutDashboard,
  Sun,
  Moon,
  ChevronDown,
  Award,
  Calendar
} from "lucide-react";

const EndoscopeIcon = ({ className }) => (
  <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" className={className}>
    <path d="M21 4a2 2 0 0 0-2-2h-2a2 2 0 0 0-2 2v2a2 2 0 0 0 2 2h2a2 2 0 0 0 2-2V4Z" />
    <path d="M19 8v3a4 4 0 0 1-4 4H7a4 4 0 0 0-4 4v3" />
    <circle cx="3" cy="20" r="2" />
  </svg>
);

const LandingPage = () => {
  const { user } = useAuth();
  const { t, lang, toggleLang, isRtl } = useLanguage();
  const isAr = lang === "ar";

  const [isDark, setIsDark] = useState(localStorage.getItem("theme") === "dark");
  const [isScrolled, setIsScrolled] = useState(false);
  const observerRef = useRef(null);

  useEffect(() => {
    if (isDark) {
      document.documentElement.classList.add("dark");
      localStorage.setItem("theme", "dark");
    } else {
      document.documentElement.classList.remove("dark");
      localStorage.setItem("theme", "light");
    }
  }, [isDark]);

  useEffect(() => {
    const handleScroll = () => setIsScrolled(window.scrollY > 60);
    window.addEventListener("scroll", handleScroll);
    return () => window.removeEventListener("scroll", handleScroll);
  }, []);

  useEffect(() => {
    observerRef.current = new IntersectionObserver((entries) => {
      entries.forEach(entry => {
        if (entry.isIntersecting) {
          entry.target.classList.add('is-visible');
          observerRef.current.unobserve(entry.target);
        }
      });
    }, { threshold: 0.08, rootMargin: '0px 0px -30px 0px' });

    document.querySelectorAll('.reveal').forEach(el => observerRef.current.observe(el));
    return () => { if (observerRef.current) observerRef.current.disconnect(); };
  }, [lang]);

  return (
    <>
      <style>{`
        @import url('https://fonts.googleapis.com/css2?family=Cormorant+Garamond:ital,wght@0,300;0,400;0,500;0,600;0,700;1,300;1,400&family=DM+Sans:wght@300;400;500;600&family=Cairo:wght@300;400;500;600;700;900&display=swap');

        :root {
          --gold: #B8955A;
          --gold-light: #D4AF7A;
          --gold-pale: #F5EDD8;
          --ink: #1A1A2E;
          --ink-mid: #2D2D44;
          --cream: #FAFAF7;
          --mist: #F2F2EE;
          --primary: var(--gold);
        }

        .dark {
          --cream: #12121C;
          --mist: #1A1A28;
          --gold-pale: #2A2520;
          --ink: #F0EDE8;
          --ink-mid: #C8C4BC;
        }

        * { box-sizing: border-box; }

        body { font-family: 'DM Sans', 'Cairo', sans-serif; }

        .font-display { font-family: 'Cormorant Garamond', serif; }
        .font-ui { font-family: 'DM Sans', 'Cairo', sans-serif; }

        /* Reveal animations */
        .reveal {
          opacity: 0;
          transform: translateY(28px);
          transition: opacity 0.8s cubic-bezier(0.22, 1, 0.36, 1), transform 0.8s cubic-bezier(0.22, 1, 0.36, 1);
        }
        .reveal.delay-1 { transition-delay: 0.1s; }
        .reveal.delay-2 { transition-delay: 0.2s; }
        .reveal.delay-3 { transition-delay: 0.3s; }
        .reveal.delay-4 { transition-delay: 0.4s; }
        .reveal.delay-5 { transition-delay: 0.5s; }
        .reveal.is-visible { opacity: 1; transform: translateY(0); }

        /* Hero entrance */
        @keyframes fadeUp {
          from { opacity: 0; transform: translateY(30px); }
          to   { opacity: 1; transform: translateY(0); }
        }
        .hero-title  { animation: fadeUp 1s cubic-bezier(0.22,1,0.36,1) 0.2s both; }
        .hero-sub    { animation: fadeUp 1s cubic-bezier(0.22,1,0.36,1) 0.4s both; }
        .hero-body   { animation: fadeUp 1s cubic-bezier(0.22,1,0.36,1) 0.55s both; }
        .hero-creds  { animation: fadeUp 1s cubic-bezier(0.22,1,0.36,1) 0.65s both; }
        .hero-btns   { animation: fadeUp 1s cubic-bezier(0.22,1,0.36,1) 0.75s both; }
        .hero-card   { animation: fadeUp 1s cubic-bezier(0.22,1,0.36,1) 0.35s both; }
        .hero-badge  { animation: fadeUp 0.8s cubic-bezier(0.22,1,0.36,1) 0.9s both; }

        /* Gold line */
        .gold-line::after {
          content: '';
          display: block;
          width: 48px;
          height: 2px;
          background: var(--gold);
          margin-top: 10px;
        }
        [dir="rtl"] .gold-line::after { margin-right: 0; }

        /* Hover card lift */
        .spec-card {
          transition: transform 0.4s cubic-bezier(0.22,1,0.36,1), box-shadow 0.4s ease, border-color 0.3s ease;
        }
        .spec-card:hover {
          transform: translateY(-6px);
          box-shadow: 0 20px 48px rgba(184,149,90,0.12);
          border-color: rgba(184,149,90,0.35) !important;
        }

        /* Blinking dot */
        @keyframes pulse-dot {
          0%, 100% { opacity: 1; transform: scale(1); }
          50% { opacity: 0.4; transform: scale(0.7); }
        }
        .pulse-dot { animation: pulse-dot 2.4s ease-in-out infinite; }

        /* WhatsApp float */
        @keyframes float-wa {
          0%,100% { transform: translateY(0) scale(1); }
          50% { transform: translateY(-5px) scale(1.03); }
        }
        .wa-float { animation: float-wa 3.5s ease-in-out infinite; }

        /* Subtle texture overlay */
        .texture-overlay {
          background-image: url("data:image/svg+xml,%3Csvg width='100' height='100' viewBox='0 0 100 100' xmlns='http://www.w3.org/2000/svg'%3E%3Cfilter id='noise'%3E%3CfeTurbulence type='fractalNoise' baseFrequency='0.85' numOctaves='4' stitchTiles='stitch'/%3E%3C/filter%3E%3Crect width='100%25' height='100%25' filter='url(%23noise)' opacity='0.03'/%3E%3C/svg%3E");
        }

        /* Ornamental divider */
        .ornament {
          display: flex;
          align-items: center;
          gap: 12px;
          color: var(--gold);
          font-size: 10px;
          letter-spacing: 0.25em;
          text-transform: uppercase;
          font-weight: 600;
        }
        .ornament::before, .ornament::after {
          content: '';
          flex: 1;
          max-width: 48px;
          height: 1px;
          background: linear-gradient(90deg, transparent, var(--gold));
        }
        .ornament::after { background: linear-gradient(90deg, var(--gold), transparent); }

        /* Nav link underline */
        .nav-link {
          position: relative;
          transition: color 0.3s ease;
        }
        .nav-link::after {
          content: '';
          position: absolute;
          bottom: -3px;
          left: 0; right: 0;
          height: 1px;
          background: var(--gold);
          transform: scaleX(0);
          transform-origin: right;
          transition: transform 0.3s ease;
        }
        .nav-link:hover::after, .nav-link:hover { color: var(--gold) !important; }
        .nav-link:hover::after { transform: scaleX(1); transform-origin: left; }

        /* Section separator */
        .section-sep {
          width: 1px;
          height: 80px;
          background: linear-gradient(to bottom, transparent, rgba(184,149,90,0.4), transparent);
          margin: 0 auto;
        }

        /* Image hover zoom */
        .img-zoom { transition: transform 0.7s cubic-bezier(0.22,1,0.36,1); }
        .img-zoom:hover { transform: scale(1.04); }

        /* Credential item hover */
        .cred-item {
          transition: transform 0.3s ease, border-color 0.3s ease;
        }
        .cred-item:hover {
          border-color: rgba(184,149,90,0.4) !important;
        }
        [dir="ltr"] .cred-item:hover { transform: translateX(4px); }
        [dir="rtl"] .cred-item:hover { transform: translateX(-4px); }

        /* Stat counter style */
        .stat-num {
          font-family: 'Cormorant Garamond', serif;
          font-weight: 700;
          line-height: 1;
          color: var(--gold);
        }

        /* Footer link hover */
        .footer-link { transition: color 0.25s ease; }
        .footer-link:hover { color: var(--gold) !important; }

        /* Active badge */
        @keyframes ripple {
          0% { transform: scale(1); opacity: 0.7; }
          100% { transform: scale(2.5); opacity: 0; }
        }
        .ripple-ring {
          position: absolute;
          inset: 0;
          border-radius: 50%;
          background: #22c55e;
          animation: ripple 2s ease-out infinite;
        }
      `}</style>

      <div
        className="min-h-screen transition-colors duration-500"
        style={{ background: 'var(--cream)', color: 'var(--ink)' }}
        dir={isRtl ? "rtl" : "ltr"}
      >

        {/* ── WhatsApp Float ── */}
        <a
          href="https://wa.me/201206070140"
          className={`wa-float fixed bottom-8 ${isAr ? 'left-8' : 'right-8'} w-[52px] h-[52px] rounded-full flex items-center justify-center z-[999] shadow-xl`}
          style={{ background: '#25d366', boxShadow: '0 8px 32px rgba(37,211,102,0.4)' }}
          target="_blank" rel="noopener noreferrer"
        >
          <MessageCircle className="w-6 h-6 text-white fill-white" />
        </a>

        {/* ── Navigation ── */}
        <nav
          className={`fixed top-0 w-full z-[100] transition-all duration-500`}
          style={{
            background: isScrolled
              ? (isDark ? 'rgba(18,18,28,0.97)' : 'rgba(250,250,247,0.97)')
              : 'transparent',
            borderBottom: isScrolled ? '1px solid rgba(184,149,90,0.15)' : '1px solid transparent',
            backdropFilter: isScrolled ? 'blur(20px)' : 'none',
            boxShadow: isScrolled ? '0 2px 24px rgba(0,0,0,0.06)' : 'none',
          }}
        >
          <div className="max-w-7xl mx-auto px-5 sm:px-8 h-[76px] flex items-center justify-between">

            {/* Logo */}
            <a href="#" className="flex items-center gap-3 no-underline">
              <div className="w-9 h-9 rounded-lg flex items-center justify-center overflow-hidden border"
                style={{ background: 'rgba(184,149,90,0.08)', borderColor: 'rgba(184,149,90,0.25)' }}>
                <img src="/favicon.ico" alt="" className="w-6 h-6 object-contain" />
              </div>
              <div className="font-display text-[20px] font-semibold tracking-wide" style={{ color: 'var(--ink)' }}>
                Mattar <span style={{ color: 'var(--gold)' }}>Clinic</span>
              </div>
            </a>

            {/* Desktop Nav */}
            <ul className="hidden md:flex items-center gap-9 m-0 p-0 list-none">
              {[
                { href: '#about', ar: 'عن الدكتور', en: 'About' },
                { href: '#specialties', ar: 'التخصصات', en: 'Specialties' },
                { href: '#clinics', ar: 'العيادات', en: 'Clinics' },
                { href: '#book', ar: 'احجز موعد', en: 'Book' },
              ].map(item => (
                <li key={item.href}>
                  <a
                    href={item.href}
                    className="nav-link font-ui text-[11px] font-semibold tracking-[0.18em] uppercase no-underline"
                    style={{ color: isDark ? 'rgba(240,237,232,0.6)' : 'rgba(26,26,46,0.55)' }}
                  >
                    {isAr ? item.ar : item.en}
                  </a>
                </li>
              ))}
            </ul>

            {/* Controls */}
            <div className="flex items-center gap-2">
              <button
                onClick={toggleLang}
                className="flex items-center gap-1.5 px-3 py-2 rounded-lg font-ui text-[10px] font-semibold tracking-[0.15em] uppercase transition-all"
                style={{
                  background: 'rgba(184,149,90,0.08)',
                  color: 'var(--gold)',
                  border: '1px solid rgba(184,149,90,0.2)'
                }}
              >
                <Globe className="w-3.5 h-3.5" />
                <span className="hidden sm:inline">{lang.toUpperCase()}</span>
              </button>

              <button
                onClick={() => setIsDark(!isDark)}
                className="p-2.5 rounded-lg transition-all"
                style={{
                  background: 'rgba(184,149,90,0.08)',
                  color: 'var(--gold)',
                  border: '1px solid rgba(184,149,90,0.2)'
                }}
              >
                {isDark ? <Sun className="w-3.5 h-3.5" /> : <Moon className="w-3.5 h-3.5" />}
              </button>

              {user ? (
                <Link
                  to="/dashboard"
                  className="flex items-center gap-2 px-4 py-2.5 rounded-lg font-ui text-[10px] font-bold tracking-[0.12em] uppercase no-underline transition-all hover:-translate-y-px"
                  style={{ background: 'var(--gold)', color: '#fff', boxShadow: '0 4px 16px rgba(184,149,90,0.35)' }}
                >
                  <LayoutDashboard className="w-3.5 h-3.5" />
                  <span className="hidden sm:inline">{t('dashboard')}</span>
                </Link>
              ) : (
                <Link
                  to="/login"
                  className="px-4 py-2.5 rounded-lg font-ui text-[10px] font-bold tracking-[0.12em] uppercase no-underline transition-all hover:-translate-y-px"
                  style={{ background: 'var(--gold)', color: '#fff', boxShadow: '0 4px 16px rgba(184,149,90,0.35)' }}
                >
                  {isAr ? "تسجيل الدخول" : "Login"}
                </Link>
              )}
            </div>
          </div>
        </nav>

        {/* ── HERO ── */}
        <section
          className="relative min-h-screen flex items-center overflow-hidden texture-overlay"
          style={{ paddingTop: '76px' }}
        >
          {/* Background */}
          <div className="absolute inset-0 z-0">
            <img
              src="/young-handsome-physician-medical-robe-with-stethoscope.jpg"
              alt=""
              className="w-full h-full object-cover"
              style={{ opacity: isDark ? 0.07 : 0.1 }}
            />
            <div className="absolute inset-0" style={{
              background: isDark
                ? 'linear-gradient(135deg, rgba(18,18,28,0.95) 40%, rgba(18,18,28,0.7) 100%)'
                : 'linear-gradient(135deg, rgba(250,250,247,0.97) 40%, rgba(250,250,247,0.75) 100%)'
            }} />
            {/* Decorative blobs — muted gold */}
            <div className="absolute" style={{
              width: 700, height: 700,
              top: -200, right: -150,
              borderRadius: '50%',
              background: 'radial-gradient(circle, rgba(184,149,90,0.08) 0%, transparent 70%)',
              filter: 'blur(40px)'
            }} />
            <div className="absolute" style={{
              width: 400, height: 400,
              bottom: 0, left: '5%',
              borderRadius: '50%',
              background: 'radial-gradient(circle, rgba(184,149,90,0.06) 0%, transparent 70%)',
              filter: 'blur(40px)'
            }} />
          </div>

          <div className="relative z-10 max-w-7xl mx-auto w-full px-5 sm:px-8 py-16 grid grid-cols-1 lg:grid-cols-[1fr_420px] gap-12 lg:gap-20 items-center">

            {/* ── Text Column ── */}
            <div>
              {/* Live badge */}
              <div className="hero-badge inline-flex items-center gap-2.5 mb-8 px-4 py-2 rounded-full border font-ui"
                style={{
                  background: 'rgba(184,149,90,0.06)',
                  borderColor: 'rgba(184,149,90,0.2)',
                  color: 'var(--gold)',
                  fontSize: '10px',
                  fontWeight: 700,
                  letterSpacing: '0.2em',
                  textTransform: 'uppercase',
                }}>
                <span className="relative w-2 h-2">
                  <span className="ripple-ring" style={{ background: '#22c55e' }} />
                  <span className="relative block w-2 h-2 rounded-full" style={{ background: '#22c55e' }} />
                </span>
                {isAr ? "الطبيب متاح الآن" : "Doctor Available Now"}
              </div>

              {/* Name */}
              <h1 className="hero-title font-display leading-tight mb-2" style={{ fontSize: 'clamp(42px, 6vw, 74px)', fontWeight: 600 }}>
                {isAr ? "د. أيمن أحمد مطر" : "Dr. Ayman Ahmed Mattar"}
              </h1>

              {/* Specialty line */}
              <p className="hero-sub font-display italic mb-8"
                style={{
                  fontSize: 'clamp(17px, 2.2vw, 22px)',
                  color: 'var(--gold)',
                  fontWeight: 300,
                  letterSpacing: '0.02em'
                }}>
                {isAr ? "طبيب الباطنة • الجهاز الهضمي • المناظير" : "Internal Medicine · Gastroenterology · Endoscopy"}
              </p>

              {/* Ornament separator */}
              <div className="ornament mb-8 w-fit">
                {isAr ? "خبرة وتميز" : "Excellence in Care"}
              </div>

              {/* Description */}
              <p className="hero-body font-ui mb-10 max-w-[500px]"
                style={{
                  fontSize: '14.5px',
                  lineHeight: 2,
                  color: isDark ? 'rgba(240,237,232,0.65)' : 'rgba(26,26,46,0.6)',
                  fontWeight: 400
                }}>
                {isAr
                  ? "طبيب متخصص في أمراض الباطنة العامة والجهاز الهضمي والمناظير، تخرج من كلية الطب – جامعة الأزهر. يعمل في مستشفى السلام الدولي بالمعادي، ومستشفى المعلمين بالزمالك، ومعهد الكبد القومي."
                  : "Specialist in Internal Medicine, Gastroenterology and Endoscopy, graduated from the Faculty of Medicine — Al-Azhar University. Practicing at As-Salam International Hospital Maadi, Teachers Hospital Zamalek, and the National Liver Institute."}
              </p>

              {/* Credentials */}
              <div className="hero-creds flex flex-col gap-2.5 mb-10">
                {[
                  { icon: <GraduationCap className="w-4 h-4" />, text: isAr ? "كلية الطب — جامعة الأزهر" : "Faculty of Medicine — Al-Azhar University" },
                  { icon: <Building2 className="w-4 h-4" />, text: isAr ? "د. ماجستير أمراض الباطنة — جامعة القاهرة (القصر العيني)" : "M.D. Internal Medicine — Cairo University (Kasr Al Ainy)" },
                  { icon: <Award className="w-4 h-4" />, text: isAr ? "دبلومة إدارة المستشفيات" : "Diploma in Hospital Management" },
                ].map((item, i) => (
                  <div key={i} className="cred-item flex items-center gap-3 px-4 py-3 rounded-xl border font-ui"
                    style={{
                      background: 'rgba(184,149,90,0.04)',
                      borderColor: 'rgba(184,149,90,0.12)',
                      fontSize: '13px',
                      fontWeight: 500,
                      color: isDark ? 'rgba(240,237,232,0.8)' : 'rgba(26,26,46,0.75)',
                    }}>
                    <span style={{ color: 'var(--gold)', flexShrink: 0 }}>{item.icon}</span>
                    {item.text}
                  </div>
                ))}
              </div>

              {/* CTAs */}
              <div className="hero-btns flex flex-wrap gap-3">
                <Link
                  to="/book-guest"
                  className="flex items-center gap-2.5 px-7 py-4 rounded-xl font-ui no-underline transition-all hover:-translate-y-0.5"
                  style={{
                    background: 'var(--gold)',
                    color: '#fff',
                    fontSize: '12px',
                    fontWeight: 700,
                    letterSpacing: '0.1em',
                    textTransform: 'uppercase',
                    boxShadow: '0 6px 24px rgba(184,149,90,0.35)'
                  }}
                >
                  <Calendar className="w-4 h-4" />
                  {isAr ? "احجز موعدك الآن" : "Book Appointment"}
                </Link>

              </div>
            </div>

            {/* ── Doctor Card ── */}
            <div className="hero-card relative w-full max-w-[420px] mx-auto">
              {/* Top float tag */}
              <div
                className="absolute top-[-16px] left-[-16px] z-20 px-4 py-2.5 rounded-xl font-ui"
                style={{
                  background: isDark ? 'rgba(18,18,28,0.9)' : 'rgba(250,250,247,0.95)',
                  border: '1px solid rgba(184,149,90,0.2)',
                  boxShadow: '0 8px 24px rgba(0,0,0,0.1)',
                  fontSize: '11px',
                  fontWeight: 700,
                  color: 'var(--gold)',
                  backdropFilter: 'blur(12px)',
                  whiteSpace: 'nowrap'
                }}
              >
                ⭐ {isAr ? "خبرة +٥ سنوات" : "+5 Years Experience"}
              </div>

              {/* Card body */}
              <div
                className="relative rounded-[28px] overflow-hidden border"
                style={{
                  background: isDark ? 'rgba(26,26,40,0.85)' : 'rgba(255,255,252,0.9)',
                  borderColor: 'rgba(184,149,90,0.18)',
                  boxShadow: '0 24px 64px rgba(0,0,0,0.1), 0 0 0 1px rgba(184,149,90,0.08)',
                  backdropFilter: 'blur(20px)'
                }}
              >
                {/* Top image area */}
                <div className="relative overflow-hidden" style={{ height: 280 }}>
                  <img
                    src="/young-handsome-physician-medical-robe-with-stethoscope.jpg"
                    alt="Dr. Ayman Mattar"
                    className="img-zoom w-full h-full object-cover object-top"
                  />
                  <div className="absolute inset-0" style={{
                    background: 'linear-gradient(to bottom, transparent 50%, var(--cream) 100%)',
                    opacity: isDark ? 0 : 0.7
                  }} />
                  <div className="absolute inset-0" style={{
                    background: 'linear-gradient(to bottom, transparent 50%, rgba(18,18,28,1) 100%)',
                    opacity: isDark ? 0.8 : 0
                  }} />
                </div>

                {/* Card content */}
                <div className="px-7 pb-7 pt-5 relative">
                  <h3 className="font-display text-center mb-1" style={{ fontSize: '26px', fontWeight: 600 }}>Dr. Ayman Mattar</h3>
                  <p className="text-center font-ui mb-6"
                    style={{ fontSize: '11px', fontWeight: 600, letterSpacing: '0.15em', textTransform: 'uppercase', color: 'var(--gold)' }}>
                    {isAr ? "طبيب باطنة وجهاز هضمي" : "Internal Medicine & Gastroenterology"}
                  </p>

                  {/* Stats row */}
                  <div className="grid grid-cols-2 gap-3 mb-5">
                    {[
                      { val: "2", label: isAr ? "عيادات" : "Clinics" },
                      { val: "3", label: isAr ? "مستشفيات" : "Hospitals" },
                    ].map((s, i) => (
                      <div key={i} className="text-center py-4 rounded-2xl border"
                        style={{
                          background: 'rgba(184,149,90,0.04)',
                          borderColor: 'rgba(184,149,90,0.14)'
                        }}>
                        <span className="stat-num text-[32px] block mb-0.5">{s.val}</span>
                        <span className="font-ui"
                          style={{ fontSize: '9px', fontWeight: 700, letterSpacing: '0.18em', textTransform: 'uppercase', color: isDark ? 'rgba(240,237,232,0.45)' : 'rgba(26,26,46,0.4)' }}>
                          {s.label}
                        </span>
                      </div>
                    ))}
                  </div>

                  {/* Status */}
                  <div className="flex items-center justify-center gap-2.5 py-3 px-4 rounded-2xl border font-ui"
                    style={{
                      background: 'rgba(34,197,94,0.06)',
                      borderColor: 'rgba(34,197,94,0.2)',
                      color: '#22c55e',
                      fontSize: '12px',
                      fontWeight: 700
                    }}>
                    <span className="relative w-2.5 h-2.5">
                      <span className="ripple-ring" style={{ background: '#22c55e' }} />
                      <span className="relative block w-2.5 h-2.5 rounded-full" style={{ background: '#22c55e' }} />
                    </span>
                    {isAr ? "يقبل حجوزات جديدة" : "Accepting New Patients"}
                  </div>
                </div>
              </div>

              {/* Bottom float tag */}
              <div
                className="absolute bottom-[-16px] right-[-16px] z-20 px-4 py-2.5 rounded-xl font-ui"
                style={{
                  background: isDark ? 'rgba(18,18,28,0.9)' : 'rgba(250,250,247,0.95)',
                  border: '1px solid rgba(184,149,90,0.2)',
                  boxShadow: '0 8px 24px rgba(0,0,0,0.1)',
                  fontSize: '11px',
                  fontWeight: 700,
                  color: 'var(--gold)',
                  backdropFilter: 'blur(12px)',
                  whiteSpace: 'nowrap'
                }}
              >
                🏥 {isAr ? "المعادي • الزمالك" : "Maady • Zamalek"}
              </div>
            </div>

          </div>

          {/* Scroll indicator */}
          <div className="absolute bottom-8 left-1/2 -translate-x-1/2 flex flex-col items-center gap-1.5 opacity-40">
            <span className="font-ui text-[9px] tracking-[0.25em] uppercase" style={{ color: 'var(--gold)' }}>scroll</span>
            <ChevronDown className="w-4 h-4" style={{ color: 'var(--gold)' }} />
          </div>
        </section>

        {/* ── Section Divider ── */}
        <div className="py-4 flex justify-center">
          <div className="section-sep" />
        </div>

        {/* ── ABOUT ── */}
        <section id="about" className="py-24 px-5 sm:px-8"
          style={{ background: isDark ? 'rgba(22,22,34,0.5)' : '#fff' }}>
          <div className="max-w-7xl mx-auto">
            <div className="grid grid-cols-1 lg:grid-cols-2 gap-16 items-center">

              {/* Image */}
              <div className="reveal relative">
                <div
                  className="relative overflow-hidden"
                  style={{ borderRadius: '24px', aspectRatio: '4/5' }}
                >
                  <img
                    src="/young-handsome-physician-medical-robe-with-stethoscope.jpg"
                    alt="Dr. Ayman Mattar"
                    className="img-zoom w-full h-full object-cover"
                  />
                  <div className="absolute inset-0" style={{
                    background: 'linear-gradient(to top, rgba(0,0,0,0.35) 0%, transparent 50%)',
                    opacity: 0.5
                  }} />
                </div>

                {/* Experience badge */}
                <div
                  className="absolute bottom-[-18px] right-[-18px] text-center py-5 px-6 z-10"
                  style={{
                    background: 'var(--gold)',
                    borderRadius: '18px',
                    boxShadow: '0 12px 32px rgba(184,149,90,0.4)'
                  }}
                >
                  <span className="font-display text-white block" style={{ fontSize: '44px', fontWeight: 700, lineHeight: 1 }}>+5</span>
                  <span className="font-ui text-white block mt-1" style={{ fontSize: '9px', fontWeight: 700, letterSpacing: '0.15em', textTransform: 'uppercase', opacity: 0.9 }}>
                    {isAr ? "سنوات خبرة" : "Years Exp"}
                  </span>
                </div>

                {/* Decorative border */}
                <div
                  className="absolute top-5 left-5 right-5 bottom-5 rounded-[20px] pointer-events-none"
                  style={{ border: '1px solid rgba(184,149,90,0.18)', zIndex: -1 }}
                />
              </div>

              {/* Text */}
              <div className="reveal delay-2">
                <div className="ornament mb-6 w-fit text-[9px]"
                  style={{ color: 'var(--gold)', letterSpacing: '0.3em' }}>
                  {isAr ? "من نحن" : "About"}
                </div>

                <h2 className="font-display mb-1 gold-line" style={{ fontSize: 'clamp(36px, 4vw, 52px)', fontWeight: 600, lineHeight: 1.15 }}>
                  {isAr ? "دكتور " : "Dr. "}
                  <span style={{ color: 'var(--gold)' }}>{isAr ? "أيمن مطر" : "Ayman Mattar"}</span>
                </h2>

                <p
                  className="font-ui mt-8 mb-10"
                  style={{
                    fontSize: '14.5px',
                    lineHeight: 2.1,
                    color: isDark ? 'rgba(240,237,232,0.65)' : 'rgba(26,26,46,0.62)'
                  }}>
                  {isAr
                    ? "طبيب متخصص في أمراض الباطنة العامة والجهاز الهضمي والمناظير، تخرج من كلية الطب – جامعة الأزهر. د. ماجستير في أمراض الباطنة العامة جامعة القاهرة (القصر العيني)، بالإضافة إلى دبلومة في إدارة المستشفيات. يعمل في عدد من أبرز المستشفيات والمراكز الطبية بالقاهرة، منها مستشفى السلام الدولي بالمعادي، ومستشفى المعلمين بالزمالك، كما يعمل بمعهد الكبد القومي."
                    : "Specialist in Internal Medicine, Gastroenterology and Endoscopy, graduated from the Faculty of Medicine at Al-Azhar University. M.D. in Internal Medicine from Cairo University (Kasr Al Ainy), along with a Diploma in Hospital Management. He practices at leading medical institutions in Cairo including As-Salam International Hospital in Maadi, Teachers Hospital in Zamalek, and the National Liver Institute."}
                </p>

                <div className="flex flex-col gap-3">
                  {[
                    isAr
                      ? "طبيب باطنة — مستشفى السلام الدولي (المعادي) ومستشفى المعلمين (الزمالك)"
                      : "Internal Medicine Physician — As-Salam International Hospital (Maadi) & Teachers Hospital (Zamalek)",
                    isAr
                      ? "طبيب جهاز هضمي — معهد الكبد القومي، القاهرة"
                      : "Gastroenterology Specialist — National Liver Institute, Cairo",
                    isAr
                      ? "د. ماجستير أمراض الباطنة — جامعة القاهرة (القصر العيني)"
                      : "M.D. Internal Medicine — Cairo University (Kasr Al Ainy)",
                    isAr
                      ? "دبلومة إدارة المستشفيات"
                      : "Diploma in Hospital Management",
                  ].map((text, i) => (
                    <div key={i} className="cred-item flex items-start gap-4 px-5 py-4 rounded-xl border"
                      style={{
                        background: 'rgba(184,149,90,0.03)',
                        borderColor: 'rgba(184,149,90,0.1)',
                      }}>
                      <span
                        className="font-display shrink-0 mt-0.5"
                        style={{ color: 'var(--gold)', fontSize: '13px', fontWeight: 700, minWidth: 28, lineHeight: 1.4 }}
                      >
                        {String(i + 1).padStart(2, '0')}
                      </span>
                      <span className="font-ui"
                        style={{
                          fontSize: '13px',
                          fontWeight: 500,
                          lineHeight: 1.7,
                          color: isDark ? 'rgba(240,237,232,0.78)' : 'rgba(26,26,46,0.72)'
                        }}>
                        {text}
                      </span>
                    </div>
                  ))}
                </div>
              </div>

            </div>
          </div>
        </section>

        {/* ── Section Divider ── */}
        <div className="py-4 flex justify-center">
          <div className="section-sep" />
        </div>

        {/* ── SPECIALTIES ── */}
        <section id="specialties" className="py-24 px-5 sm:px-8"
          style={{ background: isDark ? 'var(--mist)' : 'var(--mist)' }}>
          <div className="max-w-7xl mx-auto">

            <div className="text-center mb-16 reveal">
              <div className="ornament justify-center mb-5" style={{ fontSize: '9px' }}>
                {isAr ? "خدماتنا" : "Our Services"}
              </div>
              <h2 className="font-display" style={{ fontSize: 'clamp(34px, 4.5vw, 52px)', fontWeight: 600, lineHeight: 1.2 }}>
                {isAr ? "التخصصات " : "Medical "}
                <span style={{ color: 'var(--gold)' }}>{isAr ? "الطبية" : "Specialties"}</span>
              </h2>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
              {[
                { icon: <HeartPulse className="w-5 h-5" />, title: isAr ? "أمراض الباطنة العامة" : "General Internal Medicine", desc: isAr ? "تشخيص وعلاج أمراض القلب، الضغط، السكر، الكلى، وجميع أمراض الجهاز الداخلي." : "Diagnosis and treatment of cardiovascular diseases, hypertension, diabetes, kidney conditions, and internal disorders." },
                { icon: <Activity className="w-5 h-5" />, title: isAr ? "أمراض الجهاز الهضمي" : "Gastroenterology", desc: isAr ? "تخصص دقيق في أمراض المعدة، الأمعاء، القولون، الكبد، والبنكرياس." : "Advanced care for stomach, intestinal, colon, liver, and pancreatic conditions." },
                { icon: <EndoscopeIcon className="w-5 h-5" />, title: isAr ? "وحدة المناظير" : "Endoscopy Unit", desc: isAr ? "مناظير الجهاز الهضمي التشخيصية والعلاجية بدقة وأمان تام." : "Diagnostic and therapeutic gastrointestinal endoscopies with precision and safety." },
                { icon: <Microscope className="w-5 h-5" />, title: isAr ? "متابعة الأمراض المزمنة" : "Chronic Disease Management", desc: isAr ? "متابعة طويلة المدى لمرضى السكري وضغط الدم وبروتوكولات علاجية متكاملة." : "Long-term follow-up for diabetes, hypertension, and comprehensive treatment protocols." },
                { icon: <Stethoscope className="w-5 h-5" />, title: isAr ? "الفحص الدوري الشامل" : "Comprehensive Check-up", desc: isAr ? "برامج فحص دوري متكاملة لاكتشاف الأمراض مبكراً والحفاظ على الصحة." : "Comprehensive health screening programs for early disease detection and prevention." },
                { icon: <ClipboardList className="w-5 h-5" />, title: isAr ? "إدارة الرعاية الصحية" : "Healthcare Management", desc: isAr ? "رعاية منهجية بأعلى معايير الجودة بفضل دبلومة إدارة المستشفيات." : "With a Hospital Management Diploma, delivering systematic care to the highest standards." },
              ].map((spec, i) => (
                <div
                  key={i}
                  className={`spec-card reveal delay-${Math.min(i + 1, 5)} relative overflow-hidden rounded-[20px] p-8 border`}
                  style={{
                    background: isDark ? 'rgba(26,26,40,0.7)' : '#fff',
                    borderColor: 'rgba(184,149,90,0.12)',
                  }}
                >
                  {/* Accent line top */}
                  <div className="absolute top-0 left-0 right-0 h-[2px]"
                    style={{ background: 'linear-gradient(90deg, transparent, rgba(184,149,90,0.5), transparent)' }} />

                  <div
                    className="w-12 h-12 rounded-xl flex items-center justify-center mb-6"
                    style={{ background: 'rgba(184,149,90,0.08)', color: 'var(--gold)', border: '1px solid rgba(184,149,90,0.15)' }}
                  >
                    {spec.icon}
                  </div>

                  <h3 className="font-display mb-3" style={{ fontSize: '20px', fontWeight: 600 }}>
                    {spec.title}
                  </h3>
                  <p className="font-ui"
                    style={{
                      fontSize: '13.5px',
                      lineHeight: 1.85,
                      color: isDark ? 'rgba(240,237,232,0.55)' : 'rgba(26,26,46,0.55)'
                    }}>
                    {spec.desc}
                  </p>
                </div>
              ))}
            </div>
          </div>
        </section>

        {/* ── Section Divider ── */}
        <div className="py-4 flex justify-center">
          <div className="section-sep" />
        </div>

        {/* ── FOOTER ── */}
        <footer style={{ background: '#0E0E18', borderTop: '1px solid rgba(184,149,90,0.1)' }}>

          {/* Top accent */}
          <div className="h-[1px] w-full" style={{
            background: 'linear-gradient(90deg, transparent, rgba(184,149,90,0.35), transparent)'
          }} />

          <div className="max-w-7xl mx-auto px-5 sm:px-8 pt-16 pb-8">
            <div className="grid grid-cols-1 md:grid-cols-[2fr_1fr_1fr] gap-12 mb-12">

              {/* Brand */}
              <div>
                <a href="#" className="flex items-center gap-3 no-underline mb-5">
                  <div className="w-9 h-9 rounded-lg flex items-center justify-center"
                    style={{ background: 'rgba(184,149,90,0.12)', border: '1px solid rgba(184,149,90,0.25)' }}>
                    <EndoscopeIcon className="w-5 h-5" style={{ color: 'var(--gold)' }} />
                  </div>
                  <span className="font-display text-[19px] font-semibold text-white tracking-wide">
                    Mattar <span style={{ color: 'var(--gold)' }}>Clinic</span>
                  </span>
                </a>
                <p className="font-ui"
                  style={{ fontSize: '13px', lineHeight: 1.9, color: 'rgba(240,237,232,0.38)', maxWidth: 280 }}>
                  {isAr
                    ? "عيادة د. أيمن أحمد مطر — استشاري الباطنة، الجهاز الهضمي والمناظير. الحجوزات متاحة في المعادي والزمالك."
                    : "Dr. Ayman Ahmed Mattar Clinic — Internal Medicine, Endoscopy & GIT Consultant. Bookings in Maadi & Zamalek."}
                </p>
              </div>

              {/* Links */}
              <div>
                <div className="font-ui mb-5" style={{ fontSize: '9px', fontWeight: 700, letterSpacing: '0.25em', textTransform: 'uppercase', color: 'var(--gold)' }}>
                  {isAr ? "روابط سريعة" : "Quick Links"}
                </div>
                <ul className="flex flex-col gap-3 m-0 p-0 list-none">
                  {[
                    { href: '#about', ar: 'عن الدكتور', en: 'About' },
                    { href: '#specialties', ar: 'التخصصات', en: 'Specialties' },
                    { href: '#clinics', ar: 'العيادات', en: 'Clinics' },
                    { href: '#book', ar: 'احجز موعد', en: 'Book Now' },
                  ].map(link => (
                    <li key={link.href}>
                      <a href={link.href} className="footer-link font-ui no-underline"
                        style={{ fontSize: '13px', fontWeight: 400, color: 'rgba(240,237,232,0.38)' }}>
                        {isAr ? link.ar : link.en}
                      </a>
                    </li>
                  ))}
                </ul>
              </div>

              {/* Contact */}
              <div>
                <div className="font-ui mb-5" style={{ fontSize: '9px', fontWeight: 700, letterSpacing: '0.25em', textTransform: 'uppercase', color: 'var(--gold)' }}>
                  {isAr ? "تواصل" : "Contact"}
                </div>
                <ul className="flex flex-col gap-3 m-0 p-0 list-none">
                  <li>
                    <a href="tel:+20100000000" className="footer-link font-ui no-underline flex items-center gap-2" dir="ltr"
                      style={{ fontSize: '13px', color: 'rgba(240,237,232,0.38)' }}>
                      <Phone className="w-3.5 h-3.5 shrink-0" /> +20 100 000 0000
                    </a>
                  </li>
                  <li>
                    <a href="https://wa.me/201206070140" target="_blank" rel="noopener noreferrer"
                      className="footer-link font-ui no-underline flex items-center gap-2"
                      style={{ fontSize: '13px', color: 'rgba(240,237,232,0.38)' }}>
                      <MessageCircle className="w-3.5 h-3.5 shrink-0" /> WhatsApp
                    </a>
                  </li>
                  <li>
                    <a href="#clinics" className="footer-link font-ui no-underline flex items-start gap-2"
                      style={{ fontSize: '13px', color: 'rgba(240,237,232,0.38)' }}>
                      <MapPin className="w-3.5 h-3.5 shrink-0 mt-0.5" />
                      {isAr ? "المعادي، الزمالك، القاهرة" : "Maady, Zamalek, Cairo"}
                    </a>
                  </li>
                </ul>
              </div>

            </div>

            {/* Footer bottom */}
            <div className="pt-6 flex flex-col sm:flex-row justify-between items-center gap-3"
              style={{ borderTop: '1px solid rgba(184,149,90,0.1)' }}>
              <span className="font-ui" style={{ fontSize: '11px', color: 'rgba(240,237,232,0.3)' }}>
                © {new Date().getFullYear()} <span style={{ color: 'var(--gold)' }}>Mattar Clinic</span>. {isAr ? "جميع الحقوق محفوظة." : "All rights reserved."}
              </span>
              <span className="font-ui" style={{ fontSize: '11px', color: 'rgba(240,237,232,0.3)' }}>
                {isAr ? "د. أيمن أحمد مطر — طبيب باطنة وجهاز هضمي" : "Dr. Ayman Ahmed Mattar — Internal Medicine & GIT"}
              </span>
            </div>
          </div>
        </footer>

      </div>
    </>
  );
};

export default LandingPage;