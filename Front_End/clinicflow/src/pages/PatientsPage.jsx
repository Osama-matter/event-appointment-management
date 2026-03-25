import React, { useState, useEffect } from "react";
import { Link, useNavigate } from "react-router-dom";
import Layout from "../components/Layout";
import { medicalPatientService } from "../services/api";
import { useAuth } from "../context/AuthContext";
import { toast } from "react-hot-toast";
import { useLanguage } from "../context/LanguageContext";
import {
  Users, Search, User as UserIcon,
  Mail, Phone, Calendar,
  ChevronRight, Pencil, Trash2,
  Plus, X, Save, Loader2
} from "lucide-react";

const EMPTY_FORM = { name: "", phone: "", email: "", gender: 0, dateOfBirth: "" };

const PatientsPage = () => {
  const { isAdmin, isReceptionist } = useAuth();
  const { t, lang, isRtl } = useLanguage();
  const navigate = useNavigate();

  const [patients, setPatients] = useState([]);
  const [loading, setLoading] = useState(false);
  const [search, setSearch] = useState("");
  const [deletingId, setDeletingId] = useState(null);

  // Modal state
  const [showModal, setShowModal] = useState(false);
  const [modalMode, setModalMode] = useState("add"); // "add" | "edit"
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(EMPTY_FORM);
  const [saving, setSaving] = useState(false);

  // Delete confirm
  const [confirmDelete, setConfirmDelete] = useState(null); // patient id

  const isStaff = isAdmin || isReceptionist;
  const isAr = lang === "ar";

  useEffect(() => {
    if (isStaff) loadPatients();
  }, [isStaff]);

  const loadPatients = async () => {
    setLoading(true);
    try {
      const res = await medicalPatientService.getAll();
      setPatients(res.data || []);
    } catch {
      toast.error(isAr ? "فشل تحميل سجلات المرضى." : "Failed to load patient records.");
    } finally {
      setLoading(false);
    }
  };

  const openAdd = () => {
    setForm(EMPTY_FORM);
    setEditingId(null);
    setModalMode("add");
    setShowModal(true);
  };

  const openEdit = (e, p) => {
    e.preventDefault();
    e.stopPropagation();
    setForm({
      name: p.name || "",
      phone: p.phone || p.phoneNumber || "",
      email: p.email || "",
      gender: p.gender ?? 0,
      dateOfBirth: p.dateOfBirth ? p.dateOfBirth.substring(0, 10) : "",
    });
    setEditingId(p.id);
    setModalMode("edit");
    setShowModal(true);
  };

  const handleSave = async () => {
    if (!form.name.trim()) {
      toast.error(isAr ? "الاسم مطلوب" : "Name is required");
      return;
    }
    setSaving(true);
    try {
      if (modalMode === "add") {
        await medicalPatientService.create(form);
        toast.success(isAr ? "تمت إضافة المريض بنجاح" : "Patient added successfully");
      } else {
        await medicalPatientService.update(editingId, { id: editingId, ...form });
        toast.success(isAr ? "تم تحديث بيانات المريض" : "Patient updated successfully");
      }
      setShowModal(false);
      loadPatients();
    } catch {
      toast.error(isAr ? "حدث خطأ، حاول مرة أخرى" : "Something went wrong, please try again");
    } finally {
      setSaving(false);
    }
  };

  const handleDelete = async (id) => {
    setDeletingId(id);
    try {
      await medicalPatientService.delete(id);
      toast.success(isAr ? "تم حذف المريض بنجاح" : "Patient deleted successfully");
      setPatients(prev => prev.filter(p => p.id !== id));
    } catch {
      toast.error(isAr ? "فشل حذف المريض" : "Failed to delete patient");
    } finally {
      setDeletingId(null);
      setConfirmDelete(null);
    }
  };

  const filteredPatients = patients.filter(p =>
    p.name?.toLowerCase().includes(search.toLowerCase()) ||
    p.email?.toLowerCase().includes(search.toLowerCase()) ||
    (p.phone || p.phoneNumber)?.includes(search)
  );

  const inputCls = "w-full px-4 py-3 bg-surface border border-outline rounded-xl text-sm font-semibold text-on-surface focus:ring-4 focus:ring-primary/5 focus:border-primary outline-none transition-all placeholder:text-slate-400";
  const labelCls = "block text-[10px] font-black text-slate-400 uppercase tracking-widest mb-1.5";

  return (
    <Layout title={t('patients')}>
      <div className="max-w-[1400px] mx-auto space-y-8 pb-24" dir={isRtl ? "rtl" : "ltr"}>

        {/* Header */}
        <div className="flex flex-col gap-5 bg-surface-alt border border-outline p-6 sm:p-10 rounded-[2rem] relative overflow-hidden shadow-sm">
          <div className="absolute top-0 right-0 w-64 h-64 bg-primary/5 blur-[100px] -translate-y-1/2 translate-x-1/2" />
          <div className="relative z-10 flex items-center justify-between gap-4">
            <h1 className="text-2xl sm:text-4xl font-black tracking-tighter text-on-surface flex items-center gap-4">
              <div className="w-11 h-11 sm:w-16 sm:h-16 bg-blue-50 rounded-2xl sm:rounded-3xl flex items-center justify-center text-primary border border-blue-100 shadow-xl shrink-0">
                <Users className="w-5 h-5 sm:w-8 sm:h-8" />
              </div>
              {t('patients')}
            </h1>
            <button
              onClick={openAdd}
              className="flex items-center gap-2 px-4 sm:px-6 py-3 bg-primary hover:bg-primary/90 text-white rounded-2xl font-black text-xs sm:text-sm uppercase tracking-widest shadow-lg shadow-primary/20 transition-all active:scale-95"
            >
              <Plus className="w-4 h-4" />
              <span className="hidden sm:inline">{isAr ? "إضافة مريض" : "Add Patient"}</span>
              <span className="sm:hidden">{isAr ? "إضافة" : "Add"}</span>
            </button>
          </div>
          <div className="relative w-full group">
            <Search className={`absolute ${isRtl ? 'right-4' : 'left-4'} top-1/2 -translate-y-1/2 w-5 h-5 text-slate-300 group-focus-within:text-primary transition-colors`} />
            <input
              type="text"
              placeholder={t('searchPlaceholder')}
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className={`w-full ${isRtl ? 'pr-12 pl-5' : 'pl-12 pr-5'} py-4 bg-surface border border-outline rounded-2xl text-sm font-bold text-on-surface focus:ring-4 focus:ring-primary/5 focus:border-primary outline-none transition-all placeholder:text-slate-400 shadow-inner`}
            />
          </div>
        </div>

        {/* Count badge */}
        {!loading && filteredPatients.length > 0 && (
          <div className="flex items-center gap-3 px-1">
            <span className="text-[10px] font-black uppercase tracking-widest text-slate-400">
              {filteredPatients.length} {isAr ? "مريض" : "patients"}
            </span>
            {search && (
              <button onClick={() => setSearch("")} className="text-[10px] font-black text-primary hover:underline uppercase tracking-widest">
                {isAr ? "مسح البحث" : "Clear search"}
              </button>
            )}
          </div>
        )}

        {loading ? (
          <div className="flex flex-col items-center justify-center py-32">
            <div className="w-16 h-16 border-4 border-slate-100 border-t-primary rounded-full animate-spin mb-8" />
            <p className="text-[10px] font-black uppercase tracking-[0.3em] text-slate-400">{t('fetchingRegistry')}</p>
          </div>
        ) : filteredPatients.length === 0 ? (
          <div className="py-32 text-center bg-surface-alt border border-outline rounded-[2rem]">
            <div className="w-20 h-20 bg-surface rounded-3xl flex items-center justify-center mx-auto mb-6 border border-outline text-slate-200 shadow-sm">
              <Users className="w-10 h-10" />
            </div>
            <p className="text-slate-400 font-black text-[10px] uppercase tracking-[0.3em] mb-6">{t('noPatientsFound')}</p>
            <button onClick={openAdd} className="inline-flex items-center gap-2 px-6 py-3 bg-primary text-white rounded-2xl font-black text-xs uppercase tracking-widest shadow-lg shadow-primary/20 transition-all hover:bg-primary/90">
              <Plus className="w-4 h-4" />
              {isAr ? "إضافة أول مريض" : "Add first patient"}
            </button>
          </div>
        ) : (
          <>
            {/* MOBILE Cards */}
            <div className="flex flex-col gap-3 lg:hidden">
              {filteredPatients.map((p) => (
                <div key={p.id} className="bg-surface border border-outline rounded-[1.5rem] overflow-hidden transition-all hover:shadow-md hover:border-primary/20 group">
                  <Link to={`/patients/${p.id}`} className="flex items-center gap-4 p-4">
                    <div className="w-11 h-11 rounded-2xl bg-primary/5 flex items-center justify-center text-primary border border-primary/10 shrink-0 group-hover:bg-primary group-hover:text-white transition-all duration-300">
                      <UserIcon className="w-5 h-5" />
                    </div>
                    <div className="flex-1 min-w-0">
                      <p className="font-black text-on-surface text-sm truncate group-hover:text-primary transition-colors">{p.name}</p>
                      <div className="flex items-center gap-3 mt-0.5 flex-wrap">
                        {(p.phone || p.phoneNumber) && (
                          <span className="flex items-center gap-1.5 text-[11px] text-slate-400 font-medium">
                            <Phone className="w-3 h-3" />{p.phone || p.phoneNumber}
                          </span>
                        )}
                      </div>
                    </div>
                    <div className="flex items-center gap-2 shrink-0">
                      <span className="hidden xs:inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-emerald-50 text-emerald-500 border border-emerald-100 text-[9px] font-black uppercase">
                        <div className="w-1.5 h-1.5 rounded-full bg-emerald-500 animate-pulse" />
                        {t('active')}
                      </span>
                      <ChevronRight className="w-4 h-4 text-slate-300" />
                    </div>
                  </Link>
                  <div className="flex border-t border-outline/50">
                    <button
                      onClick={(e) => openEdit(e, p)}
                      className="flex-1 flex items-center justify-center gap-2 py-3 text-primary hover:bg-primary hover:text-white text-[11px] font-black uppercase tracking-widest transition-all border-r border-outline/50"
                    >
                      <Pencil className="w-3.5 h-3.5" />
                      {isAr ? "تعديل" : "Edit"}
                    </button>
                    <button
                      onClick={() => setConfirmDelete(p.id)}
                      className="flex-1 flex items-center justify-center gap-2 py-3 text-red-400 hover:bg-red-500 hover:text-white text-[11px] font-black uppercase tracking-widest transition-all"
                    >
                      <Trash2 className="w-3.5 h-3.5" />
                      {isAr ? "حذف" : "Delete"}
                    </button>
                  </div>
                </div>
              ))}
            </div>

            {/* DESKTOP Table */}
            <div className="hidden lg:block bg-surface border border-outline shadow-sm rounded-[2rem] overflow-hidden">
              <table className={`w-full ${isRtl ? 'text-right' : 'text-left'} border-collapse`}>
                <thead>
                  <tr className="bg-surface-alt">
                    <th className="px-8 py-6 text-[10px] font-black uppercase tracking-[0.2em] text-slate-400 border-b border-outline">{t('patientInfo')}</th>
                    <th className="px-8 py-6 text-[10px] font-black uppercase tracking-[0.2em] text-slate-400 border-b border-outline">{t('contactDetails')}</th>
                    <th className="px-8 py-6 text-[10px] font-black uppercase tracking-[0.2em] text-slate-400 border-b border-outline">{t('status')}</th>
                    <th className="px-8 py-6 text-[10px] font-black uppercase tracking-[0.2em] text-slate-400 border-b border-outline">{t('joined')}</th>
                    <th className="px-8 py-6 text-[10px] font-black uppercase tracking-[0.2em] text-slate-400 border-b border-outline">{isAr ? "إجراءات" : "Actions"}</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-outline/50">
                  {filteredPatients.map((p) => (
                    <tr key={p.id} className="hover:bg-primary/[0.03] transition-colors group">
                      <td className="px-8 py-6">
                        <div className="flex items-center gap-4">
                          <div className="w-11 h-11 rounded-2xl bg-surface-alt flex items-center justify-center text-primary group-hover:bg-primary group-hover:text-white transition-all duration-300 border border-outline shrink-0">
                            <UserIcon className="w-5 h-5" />
                          </div>
                          <div>
                            <p className="font-black text-on-surface group-hover:text-primary transition-colors">{p.name}</p>
                            <p className="text-[9px] font-black font-mono text-slate-300 uppercase tracking-widest mt-0.5">#{p.id.substring(0, 8)}</p>
                          </div>
                        </div>
                      </td>
                      <td className="px-8 py-6">
                        <div className="space-y-1.5">
                          {p.email && (
                            <div className="flex items-center gap-2.5 text-sm text-slate-500 font-medium">
                              <Mail className="w-3.5 h-3.5 opacity-40 text-primary shrink-0" />{p.email}
                            </div>
                          )}
                          {(p.phone || p.phoneNumber) && (
                            <div className="flex items-center gap-2.5 text-sm text-slate-500 font-medium">
                              <Phone className="w-3.5 h-3.5 opacity-40 text-primary shrink-0" />{p.phone || p.phoneNumber}
                            </div>
                          )}
                        </div>
                      </td>
                      <td className="px-8 py-6">
                        <span className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-full bg-emerald-50 text-emerald-500 border border-emerald-100 text-[9px] font-black uppercase tracking-widest">
                          <div className="w-1.5 h-1.5 rounded-full bg-emerald-500 animate-pulse" />
                          {t('active')}
                        </span>
                      </td>
                      <td className="px-8 py-6">
                        <div className="flex items-center gap-2 text-sm text-slate-400 font-bold">
                          <Calendar className="w-4 h-4 opacity-30 text-primary" />
                          {p.createdAt ? new Date(p.createdAt).toLocaleDateString(lang, { year: 'numeric', month: 'short', day: 'numeric' }) : '—'}
                        </div>
                      </td>
                      <td className="px-8 py-6">
                        <div className="flex items-center gap-2">
                          <Link
                            to={`/patients/${p.id}`}
                            className="p-2.5 bg-surface-alt hover:bg-primary hover:text-white text-slate-400 rounded-xl transition-all border border-outline hover:border-primary hover:shadow-md"
                            title={isAr ? "عرض السجل" : "View record"}
                          >
                            <ChevronRight className="w-4 h-4" />
                          </Link>
                          <button
                            onClick={(e) => openEdit(e, p)}
                            className="p-2.5 bg-surface-alt hover:bg-primary hover:text-white text-slate-400 rounded-xl transition-all border border-outline hover:border-primary hover:shadow-md"
                            title={isAr ? "تعديل" : "Edit"}
                          >
                            <Pencil className="w-4 h-4" />
                          </button>
                          <button
                            onClick={() => setConfirmDelete(p.id)}
                            disabled={deletingId === p.id}
                            className="p-2.5 bg-surface-alt hover:bg-red-500 hover:text-white text-slate-400 rounded-xl transition-all border border-outline hover:border-red-300 hover:shadow-md disabled:opacity-40"
                            title={isAr ? "حذف" : "Delete"}
                          >
                            {deletingId === p.id
                              ? <Loader2 className="w-4 h-4 animate-spin" />
                              : <Trash2 className="w-4 h-4" />
                            }
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </div>

      {/* ── ADD / EDIT MODAL ── */}
      {showModal && (
        <div className="fixed inset-0 z-[80] flex items-end sm:items-center justify-center p-0 sm:p-4">
          <div className="absolute inset-0 bg-black/40 backdrop-blur-sm" onClick={() => !saving && setShowModal(false)} />
          <div className="relative z-10 w-full sm:max-w-lg bg-surface rounded-t-[2rem] sm:rounded-[2rem] shadow-2xl border border-outline overflow-hidden animate-in slide-in-from-bottom-4 sm:zoom-in-95 duration-200">

            {/* Modal Header */}
            <div className="flex items-center justify-between px-6 py-5 border-b border-outline bg-surface-alt">
              <div>
                <h2 className="font-black text-on-surface text-lg">
                  {modalMode === "add"
                    ? (isAr ? "إضافة مريض جديد" : "Add New Patient")
                    : (isAr ? "تعديل بيانات المريض" : "Edit Patient")}
                </h2>
                <p className="text-[10px] font-black text-slate-400 uppercase tracking-widest mt-0.5">
                  {modalMode === "add"
                    ? (isAr ? "أدخل بيانات المريض" : "Enter patient details")
                    : (isAr ? "تحديث المعلومات" : "Update information")}
                </p>
              </div>
              <button
                onClick={() => !saving && setShowModal(false)}
                className="p-2 text-slate-400 hover:text-on-surface hover:bg-surface rounded-xl transition-all"
              >
                <X className="w-5 h-5" />
              </button>
            </div>

            {/* Modal Body */}
            <div className="p-6 space-y-4 max-h-[60vh] overflow-y-auto">
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div className="sm:col-span-2">
                  <label className={labelCls}>{isAr ? "الاسم الكامل *" : "Full Name *"}</label>
                  <input
                    type="text"
                    value={form.name}
                    onChange={e => setForm(f => ({ ...f, name: e.target.value }))}
                    placeholder={isAr ? "اسم المريض" : "Patient full name"}
                    className={inputCls}
                    autoFocus
                  />
                </div>
                <div>
                  <label className={labelCls}>{isAr ? "رقم الهاتف" : "Phone Number"}</label>
                  <input
                    type="tel"
                    value={form.phone}
                    onChange={e => setForm(f => ({ ...f, phone: e.target.value }))}
                    placeholder="01xxxxxxxxx"
                    className={inputCls}
                  />
                </div>
                <div>
                  <label className={labelCls}>{isAr ? "البريد الإلكتروني" : "Email"}</label>
                  <input
                    type="email"
                    value={form.email}
                    onChange={e => setForm(f => ({ ...f, email: e.target.value }))}
                    placeholder="example@email.com"
                    className={inputCls}
                  />
                </div>
                <div>
                  <label className={labelCls}>{isAr ? "الجنس" : "Gender"}</label>
                  <select
                    value={form.gender}
                    onChange={e => setForm(f => ({ ...f, gender: parseInt(e.target.value) }))}
                    className={inputCls}
                  >
                    <option value={0}>{isAr ? "غير محدد" : "Not specified"}</option>
                    <option value={1}>{isAr ? "ذكر" : "Male"}</option>
                    <option value={2}>{isAr ? "أنثى" : "Female"}</option>
                  </select>
                </div>
                <div>
                  <label className={labelCls}>{isAr ? "تاريخ الميلاد" : "Date of Birth"}</label>
                  <input
                    type="date"
                    value={form.dateOfBirth}
                    onChange={e => setForm(f => ({ ...f, dateOfBirth: e.target.value }))}
                    className={inputCls}
                  />
                </div>
              </div>
            </div>

            {/* Modal Footer */}
            <div className="flex gap-3 px-6 py-5 border-t border-outline bg-surface-alt">
              <button
                onClick={() => !saving && setShowModal(false)}
                disabled={saving}
                className="flex-1 py-3 font-black text-on-surface-variant bg-surface border border-outline hover:bg-surface-container rounded-2xl transition-all text-sm disabled:opacity-50"
              >
                {isAr ? "إلغاء" : "Cancel"}
              </button>
              <button
                onClick={handleSave}
                disabled={saving}
                className="flex-1 py-3 font-black text-white bg-primary hover:bg-primary/90 rounded-2xl transition-all shadow-lg shadow-primary/20 flex items-center justify-center gap-2 text-sm disabled:opacity-70"
              >
                {saving
                  ? <Loader2 className="w-4 h-4 animate-spin" />
                  : <Save className="w-4 h-4" />
                }
                {saving
                  ? (isAr ? "جارٍ الحفظ..." : "Saving...")
                  : (modalMode === "add" ? (isAr ? "إضافة" : "Add Patient") : (isAr ? "حفظ التعديلات" : "Save Changes"))}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* ── DELETE CONFIRM MODAL ── */}
      {confirmDelete && (
        <div className="fixed inset-0 z-[90] flex items-center justify-center p-4">
          <div className="absolute inset-0 bg-black/40 backdrop-blur-sm" onClick={() => !deletingId && setConfirmDelete(null)} />
          <div className="relative z-10 w-full max-w-sm bg-surface rounded-[2rem] shadow-2xl border border-outline overflow-hidden animate-in zoom-in-95 duration-200">
            <div className="p-6 text-center">
              <div className="w-16 h-16 bg-red-50 rounded-2xl flex items-center justify-center mx-auto mb-4 border border-red-100">
                <Trash2 className="w-8 h-8 text-red-400" />
              </div>
              <h3 className="font-black text-on-surface text-lg mb-2">
                {isAr ? "حذف المريض؟" : "Delete Patient?"}
              </h3>
              <p className="text-sm text-slate-400 font-medium mb-6">
                {isAr ? "هذا الإجراء لا يمكن التراجع عنه. سيتم حذف جميع البيانات المرتبطة بهذا المريض." : "This action cannot be undone. All records associated with this patient will be permanently removed."}
              </p>
              <div className="flex gap-3">
                <button
                  onClick={() => setConfirmDelete(null)}
                  disabled={!!deletingId}
                  className="flex-1 py-3 font-black text-on-surface-variant bg-surface-alt border border-outline hover:bg-surface-container rounded-2xl transition-all text-sm disabled:opacity-50"
                >
                  {isAr ? "إلغاء" : "Cancel"}
                </button>
                <button
                  onClick={() => handleDelete(confirmDelete)}
                  disabled={!!deletingId}
                  className="flex-1 py-3 font-black text-white bg-red-500 hover:bg-red-600 rounded-2xl transition-all shadow-lg shadow-red-200 flex items-center justify-center gap-2 text-sm disabled:opacity-70"
                >
                  {deletingId
                    ? <Loader2 className="w-4 h-4 animate-spin" />
                    : <Trash2 className="w-4 h-4" />
                  }
                  {deletingId ? (isAr ? "جارٍ الحذف..." : "Deleting...") : (isAr ? "تأكيد الحذف" : "Confirm Delete")}
                </button>
              </div>
            </div>
          </div>
        </div>
      )}
    </Layout>
  );
};

export default PatientsPage;