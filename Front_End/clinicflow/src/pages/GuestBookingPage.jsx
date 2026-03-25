import React, { useState, useEffect } from "react";
import { Link, useNavigate } from "react-router-dom";
import { useLanguage } from "../context/LanguageContext";
import { doctorService, appointmentService, clinicService, getFileUrl } from "../services/api";
import { toast } from "react-hot-toast";
import { Calendar, Clock, User, Phone, Mail, ChevronRight, CheckCircle2, ArrowLeft, Loader2, Building2 } from "lucide-react";

const GuestBookingPage = () => {
  const navigate = useNavigate();
  const [step, setStep] = useState(1);
  const { t, lang, isRtl } = useLanguage();
  const [clinics, setClinics] = useState([]);
  const [doctors, setDoctors] = useState([]);
  const [loading, setLoading] = useState(false);
  const [slots, setSlots] = useState([]);
  
  const isAr = lang === "ar";
  // Selections
  const [selectedClinic, setSelectedClinic] = useState(null);
  const [selectedDoctor, setSelectedDoctor] = useState(null);
  const [selectedDate, setSelectedDate] = useState(new Date().toISOString().split("T")[0]);
  const [selectedSlot, setSelectedSlot] = useState(null);
  
  // Form
  const [formData, setFormData] = useState({ name: "", phone: "", email: "", notes: "" });
  const [bookingResult, setBookingResult] = useState(null);

  useEffect(() => {
    loadClinics();
  }, []);

  const loadClinics = async () => {
    try {
      setLoading(true);
      const res = await clinicService.getAll();
      setClinics(res.data);
    } catch (err) {
      toast.error(isAr ? "فشل تحميل العيادات" : "Failed to load clinics");
    } finally {
      setLoading(false);
    }
  };

  const loadDoctors = async () => {
    try {
      setLoading(true);
      const res = await doctorService.getAll();
      setDoctors(res.data);
    } catch (err) {
      toast.error(isAr ? "فشل تحميل الأطباء" : "Failed to load doctors");
    } finally {
      setLoading(false);
    }
  };

  const handleSelectClinic = (clinic) => {
    setSelectedClinic(clinic);
    clinicService.setSelectedClinicId(clinic.id);
    setStep(2);
    loadDoctors();
  };

  const loadSlots = async () => {
    if (!selectedDoctor || !selectedDate) return;
    try {
      setLoading(true);
      // Send full ISO datetime so ASP.NET DateTime binder can parse it correctly
      const dateParam = selectedDate.includes('T') ? selectedDate : `${selectedDate}T00:00:00`;
      const res = await doctorService.getAvailableSlots(selectedDoctor.id, { date: dateParam });
      setSlots(res.data || []);
    } catch (err) {
      toast.error("Failed to load time slots");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    if (step === 3) loadSlots();
  }, [selectedDoctor, selectedDate, step]);

  const handleBook = async (e) => {
    e.preventDefault();
    if (!formData.name || !formData.phone) return toast.error("Name and Phone are required");
    
    try {
      setLoading(true);
      const payload = {
        doctorId: selectedDoctor.id,
        patientName: formData.name,
        patientPhone: formData.phone,
        patientEmail: formData.email,
        slotDateTime: selectedSlot.start,
        notes: formData.notes
      };
      const res = await appointmentService.publicBook(payload);
      setBookingResult(res.data);
      setStep(5);
      toast.success("Appointment booked successfully!");
    } catch (err) {
      const msg = err.response?.data?.detail || err.response?.data?.message || "Failed to book appointment";
      toast.error(msg);
    } finally {
      setLoading(false);
    }
  };

  // ── Render ─────────────────────────────────────────────────────────
  return (
    <div className="min-h-screen mesh-gradient noise-bg selection:bg-primary/20 py-12 px-4 sm:px-6" dir={isRtl ? "rtl" : "ltr"}>
      <div className="max-w-3xl mx-auto">
        
        {/* Header */}
        <div className="flex items-center justify-between mb-8">
          <Link to="/" className="flex items-center gap-2 text-slate-500 hover:text-primary transition-colors font-bold text-sm">
            <ArrowLeft className={`w-4 h-4 ${isRtl ? 'rotate-180' : ''}`} /> {t('backToHome')}
          </Link>
          <div className="flex items-center gap-2">
            {[1, 2, 3, 4, 5].map(s => (
              <div key={s} className={`h-1.5 w-10 rounded-full transition-all ${step >= s ? "bg-primary" : "bg-slate-200"}`} />
            ))}
          </div>
        </div>

        <div className="glass rounded-[2rem] lg:rounded-[2.5rem] p-5 sm:p-6 lg:p-12 shadow-2xl shadow-primary/5 border border-outline">

          {/* Step 1: Select Clinic */}
          {step === 1 && (
            <div className="animate-fade-in">
              <div className="flex items-center justify-between mb-10">
                <div>
                  <h2 className="text-3xl font-headline font-black text-slate-900 dark:text-white mb-2">{isAr ? "اختر العيادة" : "Choose Clinic"}</h2>
                  <p className="text-slate-500 dark:text-slate-400 font-medium">{isAr ? "اختر العيادة التي ترغب بحجز موعد فيها" : "Select the clinic you want to visit"}</p>
                </div>
              </div>
              
              {loading ? (
                <div className="h-64 flex flex-col items-center justify-center text-on-surface-variant">
                  <Loader2 className="w-10 h-10 animate-spin mb-4 text-primary" />
                  <p className="font-medium">{isAr ? "جاري تحميل العيادات..." : "Finding clinics..."}</p>
                </div>
              ) : (
                <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4 lg:gap-6">
                  {clinics.map(c => (
                    <button key={c.id} onClick={() => handleSelectClinic(c)}
                      className="group relative flex flex-col items-center p-6 sm:p-8 rounded-[2rem] bg-surface border border-outline hover:border-primary/40 hover:shadow-2xl hover:shadow-primary/10 hover:-translate-y-2 transition-all duration-500 overflow-hidden text-center shadow-sm">
                      
                      <div className="absolute -top-12 -right-12 w-32 h-32 bg-primary/5 rounded-full blur-2xl group-hover:bg-primary/10 transition-colors" />
                      
                      <div className="w-20 h-20 rounded-2xl bg-slate-100 flex items-center justify-center mb-6 group-hover:rotate-6 transition-transform overflow-hidden">
                        {c.clinicImageUrl ? (
                          <img src={getFileUrl(c.clinicImageUrl)} alt={c.name} className="w-full h-full object-cover" />
                        ) : c.logoUrl ? (
                          <img src={getFileUrl(c.logoUrl)} alt={c.name} className="w-full h-full object-cover rounded-2xl" />
                        ) : (
                          <Building2 className="w-10 h-10 text-primary" />
                        )}
                      </div>

                      <h3 className="font-headline font-black text-xl text-slate-900 dark:text-white mb-2 group-hover:text-primary transition-colors">{c.name}</h3>
                      <p className="text-xs font-bold text-slate-400 uppercase tracking-widest">{c.subdomain || "General Service"}</p>
                    </button>
                  ))}
                </div>
              )}
            </div>
          )}

          {step === 2 && (
            <div className="animate-fade-in">
                <div className="flex flex-wrap items-center justify-between gap-6 mb-10">
                  <div>
                    <h2 className="text-3xl font-headline font-black text-slate-900 dark:text-white mb-2">{t('chooseDoctor')}</h2>
                    <p className="text-slate-500 dark:text-slate-400 font-medium">{t('selectSpecialistSubtitle')}</p>
                  </div>
                  <button onClick={() => setStep(1)} className="px-4 py-2 bg-slate-100 hover:bg-slate-200 text-slate-600 rounded-xl text-xs font-bold transition-all">{isAr ? "تغيير العيادة" : "Change Clinic"}</button>
                </div>
              
              {loading ? (
                <div className="h-64 flex flex-col items-center justify-center text-on-surface-variant">
                  <Loader2 className="w-10 h-10 animate-spin mb-4 text-primary" />
                  <p className="font-medium">Finding our best specialists...</p>
                </div>
              ) : (
                <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4 lg:gap-6">
                  {doctors.map(d => (
                    <button key={d.id} onClick={() => { setSelectedDoctor(d); setStep(3); }}
                      className="group relative flex flex-col items-center p-5 sm:p-6 lg:p-8 rounded-[2rem] lg:rounded-[2.5rem] bg-surface border border-outline hover:border-primary/40 hover:shadow-2xl hover:shadow-primary/10 hover:-translate-y-2 transition-all duration-700 overflow-hidden text-center shadow-sm">
                      
                      {/* Card background decoration */}
                      <div className="absolute -top-12 -right-12 w-32 h-32 bg-primary/5 rounded-full blur-2xl group-hover:bg-primary/10 transition-colors" />
                      
                      <div className="relative mb-6">
                        <div className="w-24 h-24 rounded-3xl bg-slate-100 p-1 group-hover:rotate-6 transition-transform duration-500">
                          <div className="w-full h-full rounded-[1.25rem] bg-white overflow-hidden border-2 border-white flex items-center justify-center shadow-inner">
                            {d.photo ? (
                              <img src={getFileUrl(d.photo)} alt={d.name} className="w-full h-full object-cover group-hover:scale-110 transition-transform duration-500" />
                            ) : (
                              <div className="text-primary font-black text-3xl">{d.name.charAt(0)}</div>
                            )}
                          </div>
                        </div>
                        <div className="absolute -bottom-1 -right-1 w-8 h-8 bg-green-500 border-4 border-white rounded-full flex items-center justify-center shadow-lg">
                          <CheckCircle2 className="w-4 h-4 text-white" />
                        </div>
                      </div>

                      <div className="relative">
                        <h3 className="font-headline font-black text-xl text-slate-900 dark:text-white mb-1 group-hover:text-primary transition-colors">Dr. {d.name}</h3>
                        <p className="text-xs font-bold text-slate-400 uppercase tracking-widest mb-4">{d.specialty}</p>
                        
                        <div className="inline-flex items-center gap-2 px-4 py-2 bg-slate-50 rounded-full text-[10px] font-bold text-slate-600 group-hover:bg-primary group-hover:text-white transition-all">
                          {t('selectSpecialist')} 
                          <ChevronRight className={`w-3 h-3 ${isRtl ? 'rotate-180' : ''}`} />
                        </div>
                      </div>
                    </button>
                  ))}
                </div>
              )}
            </div>
          )}

          {step === 3 && (
            <div className="animate-fade-in">
              <div className="flex flex-wrap items-center justify-between gap-6 mb-10">
                <div>
                  <h2 className="text-3xl font-headline font-black text-slate-900 dark:text-white mb-2">{t('selectTime')}</h2>
                  <p className="text-slate-500 dark:text-slate-400 font-medium">{isAr ? "الحجز مع" : "Booking with"} <span className="font-bold text-primary">Dr. {selectedDoctor?.name}</span></p>
                </div>
                <button onClick={() => setStep(2)} className="px-4 py-2 bg-slate-100 hover:bg-slate-200 text-slate-600 rounded-xl text-xs font-bold transition-all">{t('changeDoctor') || (isAr ? "تغيير الطبيب" : "Change Doctor")}</button>
              </div>

              <div className="mb-8">
                <label className="block text-[10px] font-black uppercase tracking-widest text-slate-400 mb-4 px-1">{isAr ? "فلتر باليوم" : "Quick Day Filter"}</label>
                <div className="flex flex-wrap gap-2">
                  {[0, 1, 2, 3, 4, 5, 6].map(d => {
                    const dayNamesShort = isAr 
                      ? ["ح", "ن", "ث", "ر", "خ", "ج", "س"]
                      : ["S", "M", "T", "W", "T", "F", "S"];
                    
                    const handleDayFilter = () => {
                      const today = new Date();
                      const currentDay = today.getDay();
                      let diff = d - currentDay;
                      if (diff <= 0) diff += 7; // If today or past, go to next week's occurrence
                      
                      const targetDate = new Date();
                      targetDate.setDate(today.getDate() + diff);
                      setSelectedDate(targetDate.toISOString().split("T")[0]);
                    };

                    const isCurrentDay = new Date(selectedDate).getDay() === d;
                    
                    return (
                      <button key={d} onClick={handleDayFilter}
                        className={`w-10 h-10 sm:w-12 sm:h-12 rounded-2xl font-black text-xs transition-all border flex items-center justify-center
                          ${isCurrentDay 
                            ? "bg-primary text-white border-primary shadow-lg shadow-primary/20 scale-110" 
                            : "bg-white dark:bg-slate-800 border-slate-200 dark:border-white/5 text-slate-400 hover:border-primary/40 hover:text-primary"}`}>
                        {dayNamesShort[d]}
                      </button>
                    );
                  })}
                </div>
              </div>

              <div className="mb-10">
                <label className="block text-[10px] font-black uppercase tracking-widest text-slate-400 mb-3 px-1">{t('chooseDate')}</label>
                <div className="relative inline-block w-full sm:w-auto">
                  <Calendar className={`absolute ${isRtl ? 'right-4' : 'left-4'} top-1/2 -translate-y-1/2 w-4 h-4 text-primary`} />
                  <input type="date" value={selectedDate} onChange={e => setSelectedDate(e.target.value)} 
                    min={new Date().toISOString().split("T")[0]}
                    className={`w-full sm:w-auto ${isRtl ? 'pr-12 pl-6' : 'pl-12 pr-6'} py-3.5 rounded-2xl bg-white dark:bg-slate-800 border border-slate-200 dark:border-white/5 focus:border-primary focus:ring-4 focus:ring-primary/5 outline-none font-bold text-slate-700 dark:text-white shadow-sm transition-all`} />
                </div>
              </div>

              {loading ? (
                <div className="py-20 text-center flex flex-col items-center">
                  <Loader2 className="w-10 h-10 animate-spin text-primary mb-4" />
                  <p className="text-slate-400 font-bold text-xs uppercase tracking-widest">{t('checkingAvailability') || (isAr ? "جاري التحقق من التوافر..." : "Checking availability...")}</p>
                </div>
              ) : slots.length === 0 ? (
                <div className="py-16 text-center text-slate-400 bg-slate-50/50 rounded-3xl border border-dashed border-slate-200">
                  <Calendar className="w-10 h-10 mx-auto mb-4 opacity-20" />
                  <p className="font-bold text-sm">{t('noSlotsAvailable') || (isAr ? "لا توجد مواعيد متاحة لهذا التاريخ." : "No slots available for this date.")}</p>
                </div>
              ) : (
                <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 gap-4">
                  {slots.map((s, i) => {
                    const time = new Date(s.start).toLocaleTimeString(lang, { hour: '2-digit', minute: '2-digit' });
                    const isSelected = selectedSlot === s;
                    return (
                      <button key={i} disabled={!s.isAvailable}
                        onClick={() => setSelectedSlot(s)}
                        className={`p-4 rounded-2xl font-black transition-all text-xs flex flex-col items-center justify-center gap-2 border
                          ${!s.isAvailable ? "opacity-20 bg-slate-50 dark:bg-slate-800 cursor-not-allowed grayscale" : 
                            isSelected ? "bg-primary text-white border-primary shadow-xl shadow-primary/25 scale-105 z-10" : 
                            "bg-white dark:bg-slate-800/50 border-slate-200 dark:border-white/5 text-slate-600 dark:text-slate-300 hover:border-primary hover:text-primary hover:shadow-lg hover:shadow-slate-200/50"}`}>
                        <Clock className={`w-4 h-4 ${isSelected ? "text-white" : "text-primary"} opacity-50`} /> 
                        {time}
                      </button>
                    );
                  })}
                </div>
              )}

              <div className="mt-12 flex justify-end">
                <button disabled={!selectedSlot} onClick={() => setStep(4)}
                  className="px-10 py-4 bg-primary text-white font-bold rounded-2xl shadow-xl shadow-primary/20 hover:shadow-primary/40 hover:-translate-y-0.5 disabled:opacity-30 disabled:translate-y-0 disabled:shadow-none transition-all flex items-center gap-2 uppercase text-[10px] tracking-widest">
                  {t('continue')} <ChevronRight className={`w-4 h-4 ${isRtl ? 'rotate-180' : ''}`} />
                </button>
              </div>
            </div>
          )}

          {step === 4 && (
            <div className="animate-fade-in">
              <div className="flex items-center justify-between mb-10">
                <h2 className="text-3xl font-headline font-black text-slate-900 dark:text-white mb-2">{t('yourDetails')}</h2>
                <button onClick={() => setStep(3)} className="px-4 py-2 bg-slate-100 dark:bg-slate-800 hover:bg-slate-200 text-slate-600 dark:text-slate-400 rounded-xl text-xs font-bold transition-all">{t('back')}</button>
              </div>

              <div className="bg-primary/5 dark:bg-primary/10 border border-primary/20 rounded-[2rem] p-5 sm:p-8 mb-10 flex items-center gap-6 glass">
                <div className="w-16 h-16 bg-white dark:bg-slate-800 rounded-2xl flex items-center justify-center text-primary shadow-xl shadow-primary/10 border border-primary/5">
                  <Calendar className="w-8 h-8"/>
                </div>
                <div>
                  <p className="text-[10px] font-black uppercase tracking-[0.2em] text-primary mb-2 opacity-60">{t('appointmentSummary') || (isAr ? "ملخص الموعد" : "Appointment Summary")}</p>
                  <p className="text-xl font-headline font-black text-slate-900 dark:text-white">
                    Dr. {selectedDoctor?.name}
                  </p>
                  <p className="text-sm font-bold text-slate-500 dark:text-slate-400">
                    {selectedSlot && new Date(selectedSlot.start).toLocaleString(lang, { dateStyle: 'long', timeStyle: 'short' })}
                  </p>
                </div>
              </div>

              <form onSubmit={handleBook} className="space-y-6">
                <div className="grid sm:grid-cols-2 gap-6">
                  <div className="space-y-2">
                    <label className="block text-[10px] font-black uppercase tracking-widest text-slate-400 px-1">{t('fullName')} *</label>
                    <div className="relative">
                      <User className={`absolute ${isRtl ? 'right-4' : 'left-4'} top-1/2 -translate-y-1/2 w-4 h-4 text-slate-400`} />
                      <input required type="text" value={formData.name} onChange={e => setFormData({...formData, name: e.target.value})}
                        className={`w-full ${isRtl ? 'pr-12 pl-4' : 'pl-12 pr-4'} py-4 rounded-2xl bg-white dark:bg-slate-800 border border-slate-200 dark:border-white/10 focus:border-primary focus:ring-4 focus:ring-primary/5 outline-none font-medium text-slate-700 dark:text-white transition-all`}
                        placeholder={isAr ? "أدخل اسمك الكامل" : "Enter your full name"} />
                    </div>
                  </div>
                  <div className="space-y-2">
                    <label className="block text-[10px] font-black uppercase tracking-widest text-slate-400 px-1">{t('phoneNumber')} *</label>
                    <div className="relative">
                      <Phone className={`absolute ${isRtl ? 'right-4' : 'left-4'} top-1/2 -translate-y-1/2 w-4 h-4 text-slate-400`} />
                      <input required type="tel" value={formData.phone} onChange={e => setFormData({...formData, phone: e.target.value})}
                        className={`w-full ${isRtl ? 'pr-12 pl-4' : 'pl-12 pr-4'} py-4 rounded-2xl bg-white dark:bg-slate-800 border border-slate-200 dark:border-white/10 focus:border-primary focus:ring-4 focus:ring-primary/5 outline-none font-medium text-slate-700 dark:text-white transition-all`}
                        placeholder={isAr ? "رقم الجوال" : "Phone number"} />
                    </div>
                  </div>
                </div>
                
                <div className="space-y-2">
                  <label className="block text-[10px] font-black uppercase tracking-widest text-slate-400 px-1">{t('emailAddress')}</label>
                  <div className="relative">
                    <Mail className={`absolute ${isRtl ? 'right-4' : 'left-4'} top-1/2 -translate-y-1/2 w-4 h-4 text-slate-400`} />
                    <input type="email" value={formData.email} onChange={e => setFormData({...formData, email: e.target.value})}
                      className={`w-full ${isRtl ? 'pr-12 pl-4' : 'pl-12 pr-4'} py-4 rounded-2xl bg-white dark:bg-slate-800 border border-slate-200 dark:border-white/10 focus:border-primary focus:ring-4 focus:ring-primary/5 outline-none font-medium text-slate-700 dark:text-white transition-all`}
                      placeholder="example@email.com" />
                  </div>
                </div>

                <div className="space-y-2">
                  <label className="block text-[10px] font-black uppercase tracking-widest text-slate-400 px-1">{t('notes')}</label>
                  <textarea value={formData.notes} onChange={e => setFormData({...formData, notes: e.target.value})} rows={4}
                    className="w-full p-6 rounded-2xl bg-white dark:bg-slate-800 border border-slate-200 dark:border-white/10 focus:border-primary focus:ring-4 focus:ring-primary/5 outline-none resize-none font-medium text-slate-700 dark:text-white transition-all"
                    placeholder={isAr ? "أي ملاحظات إضافية للطبيب..." : "Any additional notes for the doctor..."} />
                </div>

                <div className="pt-6 flex justify-end">
                  <button type="submit" disabled={loading}
                    className="px-12 py-4 bg-primary text-white font-black rounded-2xl shadow-xl shadow-primary/20 hover:shadow-primary/40 hover:-translate-y-0.5 disabled:opacity-50 disabled:translate-y-0 transition-all flex items-center gap-3 uppercase text-xs tracking-widest">
                    {loading ? (isAr ? "جاري الحجز..." : "Booking...") : t('confirmBooking')}
                  </button>
                </div>
              </form>
            </div>
          )}

          {step === 5 && bookingResult && (
            <div className="animate-fade-in text-center py-8 sm:py-12">
              <div className="w-20 h-20 sm:w-24 sm:h-24 bg-emerald-50 text-emerald-500 rounded-3xl flex items-center justify-center mx-auto mb-6 shadow-xl shadow-emerald-500/10 border border-emerald-100 animate-bounce">
                <CheckCircle2 className="w-10 h-10 sm:w-12 sm:h-12" />
              </div>
              <h2 className="text-2xl sm:text-4xl font-headline font-black text-slate-900 dark:text-white mb-3">
                {t('bookingConfirmed') || (isAr ? "تم تأكيد الحجز!" : "Booking Confirmed!")}
              </h2>
              <p className="text-slate-500 font-medium mb-8 max-w-md mx-auto leading-relaxed text-sm sm:text-base px-2">
                {isAr ? "تم تأكيد موعدك مع" : "Your appointment with"} <span className="font-bold text-slate-900 dark:text-white">Dr. {bookingResult.doctorName}</span> {isAr ? "بنجاح. نتطلع لرؤيتك قريباً." : "has been confirmed successfully."}
              </p>

              <div className="bg-surface border border-outline rounded-[2rem] p-6 sm:p-10 mb-8 w-full relative overflow-hidden shadow-xl">
                <div className="absolute top-0 right-0 w-32 h-32 bg-primary/5 rounded-bl-[100px] -z-10" />
                <p className="text-[10px] font-black uppercase tracking-[0.2em] text-slate-400 mb-4 text-center">
                  {t('yourReference') || (isAr ? "رقم المرجع الخاص بك" : "Your Booking Reference")}
                </p>
                <div className="text-lg sm:text-3xl font-black font-mono tracking-widest text-primary mb-6 bg-surface-alt px-4 sm:px-8 py-4 rounded-2xl border border-outline text-center shadow-inner break-all">
                  {bookingResult.bookingReference}
                </div>
                <p className="text-xs text-slate-400 font-bold text-center italic">
                  {t('saveReferenceHint') || (isAr ? "احفظ هذا المرجع لتعديل أو إلغاء حجزك لاحقاً." : "Save this reference to manage your booking later.")}
                </p>
              </div>

              <div className="flex flex-col sm:flex-row justify-center gap-3 sm:gap-4">
                <Link to="/" className="px-8 py-4 bg-surface-alt text-on-surface rounded-2xl font-black text-xs uppercase tracking-widest hover:bg-outline transition-all border border-outline text-center">
                  {t('backToHome')}
                </Link>
                <Link to="/manage-booking" className="px-8 py-4 bg-primary text-white rounded-2xl font-black text-xs uppercase tracking-widest shadow-lg shadow-primary/20 hover:shadow-primary/40 hover:-translate-y-0.5 transition-all text-center">
                  {t('manageBookings') || (isAr ? "إدارة الحجوزات" : "Manage Bookings")}
                </Link>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
};

export default GuestBookingPage;
