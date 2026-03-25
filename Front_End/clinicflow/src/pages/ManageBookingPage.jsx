import React, { useState, useEffect } from "react";
import { useParams, Link } from "react-router-dom";
import Layout from "../components/Layout";
import { medicalPatientService, visitService, doctorService, getFileUrl } from "../services/api";
import { toast } from "react-hot-toast";
import {
  ArrowLeft, Plus, Activity, FileText, ClipboardList, Stethoscope,
  Pill, Trash2, Save, CheckCircle2, Edit, Beaker, ImageIcon, FileSearch,
  User, Calendar, ChevronRight, X, AlertCircle
} from "lucide-react";
import { useAuth } from "../context/AuthContext";
import axios from "axios";

/* ─── Diagnosis Pill ─── */
const DiagnosisPill = ({ diagnosis }) => (
  <span className="inline-flex items-center gap-1.5 bg-rose-50 border border-rose-100 text-rose-700 px-2.5 py-1 rounded-lg text-xs font-black shadow-sm">
    <CheckCircle2 className="w-3 h-3" />
    {diagnosis.icd10Code && (
      <span className="font-mono text-[10px] opacity-70 tracking-tighter">{diagnosis.icd10Code}</span>
    )}
    {diagnosis.description}
  </span>
);

const isVitalDanger = (field, val) => {
  if (!val) return false;
  const num = parseFloat(val);
  if (field === "bloodPressure") {
    const parts = val.toString().split("/");
    if (parts.length === 2) {
      const s = parseInt(parts[0]), d = parseInt(parts[1]);
      return s > 140 || s < 90 || d > 90 || d < 60;
    }
  }
  if (field === "heartRate") return num > 110 || num < 50;
  if (field === "temperature") return num > 38.0 || num < 35.5;
  if (field === "po2") return num < 94;
  if (field === "rbs") return num > 200 || num < 70;
  if (field === "bmi") return num > 30 || num < 18.5;
  return false;
};

const ICDAutoComplete = ({ code, description, onChangeCode, onChangeDesc }) => {
  const [query, setQuery] = useState(description);
  const [results, setResults] = useState([]);
  const [isOpen, setIsOpen] = useState(false);

  useEffect(() => {
    const timeout = setTimeout(async () => {
      if (query && query.length > 2 && isOpen) {
        try {
          const res = await axios.get(
            `https://clinicaltables.nlm.nih.gov/api/icd10cm/v3/search?sf=code,name&terms=${query}`
          );
          setResults(res.data[3] || []);
        } catch (e) { }
      } else {
        setResults([]);
      }
    }, 400);
    return () => clearTimeout(timeout);
  }, [query, isOpen]);

  // Sync external changes
  useEffect(() => {
    if (description !== query && !isOpen) {
      setQuery(description);
    }
  }, [description, isOpen]);

  return (
    <div className="relative flex-1 grid grid-cols-[140px_1fr] gap-3">
      <div className="relative">
        <label className="block text-[10px] font-black text-on-surface-variant/40 uppercase tracking-widest mb-1.5 pl-1">
          ICD-10 Code
        </label>
        <input
          type="text"
          placeholder="E11.9"
          value={code}
          onChange={(e) => onChangeCode(e.target.value)}
          className="w-full p-3 border border-outline rounded-xl bg-surface text-sm font-bold text-on-surface outline-none focus:border-primary transition-colors hover:border-primary/30"
        />
      </div>
      <div className="relative">
        <label className="block text-[10px] font-black text-on-surface-variant/40 uppercase tracking-widest mb-1.5 pl-1">
          Diagnosis Description
        </label>
        <input
          type="text"
          placeholder="Enter diagnosis or search ICD..."
          value={query}
          onFocus={() => setIsOpen(true)}
          onChange={(e) => {
            setQuery(e.target.value);
            onChangeDesc(e.target.value);
          }}
          onBlur={() => setTimeout(() => setIsOpen(false), 200)}
          className="w-full p-3 border border-outline rounded-xl bg-surface text-sm font-bold text-on-surface outline-none focus:border-primary transition-colors hover:border-primary/30"
        />
        {isOpen && results.length > 0 && (
          <div className="absolute top-[calc(100%+8px)] left-0 right-0 bg-surface border border-outline rounded-2xl shadow-2xl z-50 max-h-64 overflow-y-auto custom-scrollbar ring-8 ring-black/5 animate-in fade-in slide-in-from-top-2 duration-200">
            {results.map((r, i) => (
              <div
                key={i}
                className="p-4 hover:bg-primary/5 cursor-pointer border-b border-outline/30 last:border-0 flex items-center gap-4 transition-colors text-on-surface group/item"
                onClick={() => {
                  onChangeCode(r[0]);
                  onChangeDesc(r[1]);
                  setQuery(r[1]);
                  setIsOpen(false);
                }}
              >
                <span className="bg-primary/10 text-primary px-2.5 py-1.5 rounded-lg text-xs font-black shrink-0 group-hover/item:bg-primary group-hover/item:text-white transition-colors">
                  {r[0]}
                </span>
                <span className="text-sm font-bold leading-tight">{r[1]}</span>
              </div>
            ))}
          </div>
        )}
        {!code && query && !isOpen && (
          <div className="absolute right-3 top-1/2 -translate-y-1/2 flex items-center gap-1.5 bg-slate-100 text-slate-500 px-2 py-0.5 rounded-lg text-[8px] font-black uppercase tracking-widest border border-slate-200">
            <Edit className="w-2.5 h-2.5" /> Custom
          </div>
        )}
      </div>
    </div>
  );
};

const EMPTY_VISIT_FORM = {
  doctorId: "",
  visitType: 1,
  visitDate: new Date().toISOString().substring(0, 16),
  symptoms: "",
  notes: "",
  // Vitals
  bloodPressure: "", heartRate: "", temperature: "", po2: "", rbs: "",
  weight: "", height: "", bmi: "",
  // Examination
  generalExamination: "", localExamination: "", physicalNotes: "",
  // Respiratory
  resp_Inspection: "", resp_Palpation: "", resp_Percussion: "", resp_Auscultation: "",
  // CVS
  cvs_Pulse: "", cvs_HeartSounds: "", cvs_Murmurs: "", cvs_Edema: "",
  // CNS
  cns_Consciousness: "", cns_MotorPower: "", cns_Sensation: "", cns_Reflexes: "",
  // GIT
  git_Inspection: "", git_Palpation: "", git_Percussion: "", git_Auscultation: "",
  // MSK
  msk_Swelling: "", msk_Tenderness: "", msk_Rom: "", msk_Deformity: "",
  // Skin
  skin_Rash: "", skin_Ulcers: "", skin_Pigmentation: "", skin_Infection: "",
  // Dynamic tables
  diagnoses: [{ icd10Code: "", description: "" }],
  prescriptions: [{ medicationName: "", dosage: "", instructions: "", duration: "" }],
  labOrders: [{ testName: "" }],
  imagingOrders: [{ imagingType: "", bodyPart: "", imageData: null, imageUrl: null }],
  results: [{ labResult: "", imagingResult: "", otherResult: "", imageData: null, imageUrl: null }],
  // Patient persistent data
  allergies: "", chronicDiseases: "", drugHistory: "",
};

const MedicalRecordPage = () => {
  const { id } = useParams();
  const { user } = useAuth();

  const [patient, setPatient] = useState(null);
  const [visits, setVisits] = useState([]);
  const [doctors, setDoctors] = useState([]);
  const [loading, setLoading] = useState(true);
  const [submitting, setSubmitting] = useState(false);

  // 'history' | 'new-visit' | 'chart-detail' | 'edit-visit'
  const [viewMode, setViewMode] = useState("history");
  const [selectedVisit, setSelectedVisit] = useState(null);
  const [loadingChart, setLoadingChart] = useState(false);

  const [visitData, setVisitData] = useState(EMPTY_VISIT_FORM);

  useEffect(() => {
    if (id) {
      loadData();
      loadDoctors();
    }
  }, [id]);

  const loadData = async () => {
    if (!id) return;
    try {
      const [patientRes, visitsRes] = await Promise.all([
        medicalPatientService.getById(id),
        visitService.getByPatient(id),
      ]);
      setPatient(patientRes.data);

      // ✅ FIX 1: Deduplicate visits by id to prevent duplicate cards
      const rawVisits = visitsRes.data || [];
      const uniqueVisits = rawVisits.filter(
        (v, index, self) => index === self.findIndex((t) => t.id === v.id)
      );
      setVisits(uniqueVisits);

      // Sync persistent data
      setVisitData((prev) => ({
        ...prev,
        allergies: patientRes.data.allergies || "",
        chronicDiseases: patientRes.data.chronicDiseases || "",
        drugHistory: patientRes.data.drugHistory || "",
      }));
    } catch (err) {
      toast.error("Error loading patient records");
    } finally {
      setLoading(false);
    }
  };

  const loadDoctors = async () => {
    try {
      const res = await doctorService.getAll();
      setDoctors(res.data || []);
      if (res.data && res.data.length > 0) {
        setVisitData((prev) => ({ ...prev, doctorId: res.data[0].id }));
      }
    } catch (err) {
      console.error(err);
    }
  };

  const openFullChart = async (visitId) => {
    setLoadingChart(true);
    try {
      const res = await visitService.getById(visitId);
      setSelectedVisit(res.data);
      setViewMode("chart-detail");
    } catch (err) {
      toast.error("Failed to load full medical chart.");
      console.error(err);
    } finally {
      setLoadingChart(false);
    }
  };

  // ✅ FIX 5: BMI Auto-calculation with proper functional update to avoid stale closure
  useEffect(() => {
    if (visitData.weight && visitData.height) {
      const w = parseFloat(visitData.weight);
      const h = parseFloat(visitData.height) / 100;
      if (w > 0 && h > 0) {
        const bmiVal = (w / (h * h)).toFixed(1);
        setVisitData((prev) => {
          if (prev.bmi === bmiVal) return prev;
          return { ...prev, bmi: bmiVal };
        });
      }
    }
  }, [visitData.weight, visitData.height]);

  const openEditVisit = async (visitId) => {
    setLoadingChart(true);
    try {
      const res = await visitService.getById(visitId);
      const v = res.data;
      setVisitData({
        id: v.id,
        doctorId: v.doctorId,
        visitType: v.visitType,
        visitDate: new Date(
          new Date(v.visitDate).getTime() - new Date().getTimezoneOffset() * 60000
        )
          .toISOString()
          .slice(0, 16),
        symptoms: v.symptoms || "",
        notes: v.notes || "",
        // ✅ FIX 3: Vitals defined once (removed duplicate block)
        bloodPressure: v.vitals?.bloodPressure || "",
        heartRate: v.vitals?.heartRate || "",
        temperature: v.vitals?.temperature || "",
        po2: v.vitals?.po2 || "",
        rbs: v.vitals?.rbs || "",
        weight: v.vitals?.weight || "",
        height: v.vitals?.height || "",
        bmi: v.vitals?.bmi || "",
        // Examination
        generalExamination: v.examination?.generalExamination || "",
        localExamination: v.examination?.localExamination || "",
        physicalNotes: v.examination?.physicalNotes || "",
        // Respiratory
        resp_Inspection: v.examination?.resp_Inspection || "",
        resp_Palpation: v.examination?.resp_Palpation || "",
        resp_Percussion: v.examination?.resp_Percussion || "",
        resp_Auscultation: v.examination?.resp_Auscultation || "",
        // CVS
        cvs_Pulse: v.examination?.cvs_Pulse || "",
        cvs_HeartSounds: v.examination?.cvs_HeartSounds || "",
        cvs_Murmurs: v.examination?.cvs_Murmurs || "",
        cvs_Edema: v.examination?.cvs_Edema || "",
        // CNS
        cns_Consciousness: v.examination?.cns_Consciousness || "",
        cns_MotorPower: v.examination?.cns_MotorPower || "",
        cns_Sensation: v.examination?.cns_Sensation || "",
        cns_Reflexes: v.examination?.cns_Reflexes || "",
        // GIT
        git_Inspection: v.examination?.git_Inspection || "",
        git_Palpation: v.examination?.git_Palpation || "",
        git_Percussion: v.examination?.git_Percussion || "",
        git_Auscultation: v.examination?.git_Auscultation || "",
        // MSK
        msk_Swelling: v.examination?.msk_Swelling || "",
        msk_Tenderness: v.examination?.msk_Tenderness || "",
        msk_Rom: v.examination?.msk_Rom || "",
        msk_Deformity: v.examination?.msk_Deformity || "",
        // Skin
        skin_Rash: v.examination?.skin_Rash || "",
        skin_Ulcers: v.examination?.skin_Ulcers || "",
        skin_Pigmentation: v.examination?.skin_Pigmentation || "",
        skin_Infection: v.examination?.skin_Infection || "",
        // Dynamic tables
        diagnoses:
          v.diagnoses?.length > 0
            ? v.diagnoses.map((d) => ({ icd10Code: d.icd10Code || "", description: d.description || "" }))
            : [{ icd10Code: "", description: "" }],
        prescriptions:
          v.prescriptions?.length > 0
            ? v.prescriptions.map((p) => ({
              medicationName: p.medicationName || "",
              dosage: p.dosage || "",
              instructions: p.instructions || "",
              duration: p.duration || "",
            }))
            : [{ medicationName: "", dosage: "", instructions: "", duration: "" }],
        labOrders:
          v.labOrders?.length > 0
            ? v.labOrders.map((l) => ({ testName: l.testName || "" }))
            : [{ testName: "" }],
        imagingOrders:
          v.imagingOrders?.length > 0
            ? v.imagingOrders.map((i) => ({
              imagingType: i.imagingType || "",
              bodyPart: i.bodyPart || "",
              imageUrl: i.imageUrl || null,
              imageData: i.imageData || null,
            }))
            : [{ imagingType: "", bodyPart: "", imageData: null, imageUrl: null }],
        results:
          v.results?.length > 0
            ? v.results.map((r) => ({
              labResult: r.labResult || "",
              imagingResult: r.imagingResult || "",
              otherResult: r.otherResult || "",
              imageData: r.imageData || null,
              imageUrl: r.imageUrl || null,
            }))
            : [{ labResult: "", imagingResult: "", otherResult: "", imageData: null, imageUrl: null }],
        allergies: patient?.allergies || "",
        chronicDiseases: patient?.chronicDiseases || "",
        drugHistory: patient?.drugHistory || "",
      });
      setViewMode("edit-visit");
    } catch (err) {
      toast.error("Failed to load chart for editing");
      console.error(err);
    } finally {
      setLoadingChart(false);
    }
  };

  const handleDeleteVisit = async (visitId) => {
    if (!window.confirm("Are you sure you want to permanently delete this comprehensive medical record?")) return;
    try {
      await visitService.delete(visitId);
      toast.success("Medical record deleted successfully.");
      loadData();
    } catch (err) {
      toast.error("Failed to delete record.");
    }
  };

  // ─── Lists Management ───
  const addDiagnosisRow = () =>
    setVisitData((prev) => ({ ...prev, diagnoses: [...prev.diagnoses, { icd10Code: "", description: "" }] }));
  const updateDiagnosis = (index, field, value) => {
    const updated = [...visitData.diagnoses];
    updated[index][field] = value;
    setVisitData({ ...visitData, diagnoses: updated });
  };
  const removeDiagnosis = (index) =>
    setVisitData((prev) => ({ ...prev, diagnoses: prev.diagnoses.filter((_, i) => i !== index) }));

  const addPrescriptionRow = () =>
    setVisitData((prev) => ({
      ...prev,
      prescriptions: [...prev.prescriptions, { medicationName: "", dosage: "", instructions: "", duration: "" }],
    }));
  const updatePrescription = (index, field, value) => {
    const updated = [...visitData.prescriptions];
    updated[index][field] = value;
    setVisitData({ ...visitData, prescriptions: updated });
  };
  const removePrescription = (index) =>
    setVisitData((prev) => ({ ...prev, prescriptions: prev.prescriptions.filter((_, i) => i !== index) }));

  const addLabOrderRow = () =>
    setVisitData((prev) => ({ ...prev, labOrders: [...prev.labOrders, { testName: "" }] }));
  const updateLabOrder = (index, field, value) => {
    const updated = [...visitData.labOrders];
    updated[index][field] = value;
    setVisitData({ ...visitData, labOrders: updated });
  };
  const removeLabOrder = (index) =>
    setVisitData((prev) => ({ ...prev, labOrders: prev.labOrders.filter((_, i) => i !== index) }));

  const addImagingRow = () =>
    setVisitData((prev) => ({
      ...prev,
      imagingOrders: [...prev.imagingOrders, { imagingType: "", bodyPart: "", imageData: null, imageUrl: null }],
    }));
  const updateImaging = (index, field, value) => {
    const updated = [...visitData.imagingOrders];
    updated[index][field] = value;
    setVisitData({ ...visitData, imagingOrders: updated });
  };
  const removeImaging = (index) =>
    setVisitData((prev) => ({ ...prev, imagingOrders: prev.imagingOrders.filter((_, i) => i !== index) }));

  const addResultRow = () =>
    setVisitData((prev) => ({
      ...prev,
      results: [
        ...prev.results,
        { labResult: "", imagingResult: "", otherResult: "", imageData: null, imageUrl: null },
      ],
    }));
  const updateResult = (index, field, value) => {
    const newResults = [...visitData.results];
    newResults[index][field] = value;
    setVisitData({ ...visitData, results: newResults });
  };

  // ✅ FIX 4: Unified upload handler — consistent response parsing
  const resolveUploadUrl = (uploadResponse) => {
    if (!uploadResponse) return null;
    if (typeof uploadResponse === "string") return uploadResponse;
    if (uploadResponse?.data?.url) return uploadResponse.data.url;
    if (uploadResponse?.url) return uploadResponse.url;
    return null;
  };

  const handleResultFileChange = async (index, file) => {
    if (!file) return;
    try {
      const reader = new FileReader();
      reader.onloadend = () => updateResult(index, "imageData", reader.result);
      reader.readAsDataURL(file);

      const uploadResponse = await visitService.uploadImage(file);
      const imageUrl = resolveUploadUrl(uploadResponse);
      if (imageUrl) updateResult(index, "imageUrl", imageUrl);
      toast.success("Result image attached");
    } catch (err) {
      toast.error("Failed to upload result image");
    }
  };
  const removeResult = (index) =>
    setVisitData((prev) => ({ ...prev, results: prev.results.filter((_, i) => i !== index) }));

  const handleFileChange = async (index, file) => {
    if (!file) return;

    const reader = new FileReader();
    reader.onloadend = () => {
      setVisitData((prev) => {
        const newOrders = [...prev.imagingOrders];
        newOrders[index] = { ...newOrders[index], imageData: reader.result };
        return { ...prev, imagingOrders: newOrders };
      });
    };
    reader.readAsDataURL(file);

    try {
      const uploadResponse = await visitService.uploadImage(file);
      const serverUrl = resolveUploadUrl(uploadResponse);
      if (serverUrl) {
        setVisitData((prev) => {
          const newOrders = [...prev.imagingOrders];
          newOrders[index] = { ...newOrders[index], imageUrl: serverUrl };
          return { ...prev, imagingOrders: newOrders };
        });
      }
      toast.success("Clinical image uploaded successfully");
    } catch (error) {
      console.error("Upload failed", error);
      toast.error("Failed to upload image to server storage");
    }
  };

  const handleSubmitVisit = async (e) => {
    e.preventDefault();
    if (!visitData.doctorId) {
      toast.error("Please select a doctor");
      return;
    }

    const hasVitals =
      visitData.bloodPressure || visitData.heartRate || visitData.temperature ||
      visitData.po2 || visitData.rbs || visitData.weight || visitData.height;

    // ✅ FIX 2: Check ALL examination fields, not just 3
    const hasExam =
      visitData.generalExamination || visitData.localExamination || visitData.physicalNotes ||
      visitData.resp_Inspection || visitData.resp_Palpation || visitData.resp_Percussion || visitData.resp_Auscultation ||
      visitData.cvs_Pulse || visitData.cvs_HeartSounds || visitData.cvs_Murmurs || visitData.cvs_Edema ||
      visitData.cns_Consciousness || visitData.cns_MotorPower || visitData.cns_Sensation || visitData.cns_Reflexes ||
      visitData.git_Inspection || visitData.git_Palpation || visitData.git_Percussion || visitData.git_Auscultation ||
      visitData.msk_Swelling || visitData.msk_Tenderness || visitData.msk_Rom || visitData.msk_Deformity ||
      visitData.skin_Rash || visitData.skin_Ulcers || visitData.skin_Pigmentation || visitData.skin_Infection;

    const patientUpdatePayload = {
      id: patient.id,
      name: patient.name,
      phone: patient.phone,
      gender: patient.gender,
      dateOfBirth: patient.dateOfBirth,
      allergies: visitData.allergies,
      chronicDiseases: visitData.chronicDiseases,
      drugHistory: visitData.drugHistory,
    };

    const payload = {
      patientId: id,
      doctorId: visitData.doctorId,
      visitType: visitData.visitType,
      visitDate: new Date(visitData.visitDate).toISOString(),
      symptoms: visitData.symptoms,
      notes: visitData.notes,

      vitals: hasVitals
        ? {
          bloodPressure: visitData.bloodPressure || null,
          heartRate: visitData.heartRate ? parseInt(visitData.heartRate) : null,
          temperature: visitData.temperature ? parseFloat(visitData.temperature) : null,
          po2: visitData.po2 ? parseFloat(visitData.po2) : null,
          rbs: visitData.rbs ? parseFloat(visitData.rbs) : null,
          weight: visitData.weight ? parseFloat(visitData.weight) : null,
          height: visitData.height ? parseFloat(visitData.height) : null,
          bmi: visitData.bmi ? parseFloat(visitData.bmi) : null,
        }
        : null,

      examination: hasExam
        ? {
          generalExamination: visitData.generalExamination,
          localExamination: visitData.localExamination,
          physicalNotes: visitData.physicalNotes,
          resp_Inspection: visitData.resp_Inspection,
          resp_Palpation: visitData.resp_Palpation,
          resp_Percussion: visitData.resp_Percussion,
          resp_Auscultation: visitData.resp_Auscultation,
          cvs_Pulse: visitData.cvs_Pulse,
          cvs_HeartSounds: visitData.cvs_HeartSounds,
          cvs_Murmurs: visitData.cvs_Murmurs,
          cvs_Edema: visitData.cvs_Edema,
          cns_Consciousness: visitData.cns_Consciousness,
          cns_MotorPower: visitData.cns_MotorPower,
          cns_Sensation: visitData.cns_Sensation,
          cns_Reflexes: visitData.cns_Reflexes,
          git_Inspection: visitData.git_Inspection,
          git_Palpation: visitData.git_Palpation,
          git_Percussion: visitData.git_Percussion,
          git_Auscultation: visitData.git_Auscultation,
          msk_Swelling: visitData.msk_Swelling,
          msk_Tenderness: visitData.msk_Tenderness,
          msk_Rom: visitData.msk_Rom,
          msk_Deformity: visitData.msk_Deformity,
          skin_Rash: visitData.skin_Rash,
          skin_Ulcers: visitData.skin_Ulcers,
          skin_Pigmentation: visitData.skin_Pigmentation,
          skin_Infection: visitData.skin_Infection,
        }
        : null,

      diagnoses: visitData.diagnoses.filter((d) => d.description.trim() !== ""),
      prescriptions: visitData.prescriptions.filter((p) => p.medicationName.trim() !== ""),
      labOrders: visitData.labOrders.filter((l) => l.testName.trim() !== ""),
      imagingOrders: visitData.imagingOrders.filter(
        (i) => i.imagingType.trim() !== "" || i.bodyPart.trim() !== ""
      ),
      results: visitData.results
        .filter(
          (r) =>
            r.labResult.trim() !== "" ||
            r.imagingResult.trim() !== "" ||
            r.otherResult.trim() !== "" ||
            r.imageUrl
        )
        .map((r) => ({
          labResult: r.labResult,
          imagingResult: r.imagingResult,
          otherResult: r.otherResult,
          imageData: r.imageData,
          imageUrl: r.imageUrl,
        })),
    };

    setSubmitting(true);
    try {
      await medicalPatientService.update(id, patientUpdatePayload);

      if (viewMode === "edit-visit") {
        payload.id = visitData.id;
        await visitService.updateComprehensive(visitData.id, payload);
        toast.success("Clinical record updated successfully!");
      } else {
        await visitService.createComprehensive(payload);
        toast.success("Comprehensive clinical visit saved successfully!");
      }

      setViewMode("history");
      loadData();

      // Reset form (keep allergies/chronic/drug from patient)
      setVisitData((prev) => ({
        ...EMPTY_VISIT_FORM,
        doctorId: prev.doctorId,
        allergies: prev.allergies,
        chronicDiseases: prev.chronicDiseases,
        drugHistory: prev.drugHistory,
        visitDate: new Date().toISOString().substring(0, 16),
      }));
    } catch (err) {
      toast.error("Error saving clinical record");
      console.error(err);
    } finally {
      setSubmitting(false);
    }
  };

  if (loading)
    return (
      <Layout>
        <div className="p-10 text-center animate-pulse font-bold text-slate-400">
          Loading Clinical Sandbox...
        </div>
      </Layout>
    );
  if (!patient)
    return (
      <Layout>
        <div className="p-10 text-center text-red-500 font-bold">Patient record not found.</div>
      </Layout>
    );

  const isFormMode = viewMode === "new-visit" || viewMode === "edit-visit";

  return (
    <Layout title={`${patient.name} - Clinical Record`}>
      <div className="max-w-[1200px] mx-auto space-y-8 pb-40">

        {/* Top Header */}
        <div className="flex items-center justify-between">
          <Link
            to="/patients"
            className="flex items-center gap-2 text-slate-400 hover:text-primary transition-colors font-bold bg-surface px-4 py-2 border border-outline rounded-xl hover:shadow-sm"
          >
            <ArrowLeft className="w-4 h-4" /> Patients Directory
          </Link>

          <div className="flex bg-surface border border-outline rounded-xl p-1 shadow-sm">
            <button
              onClick={() => setViewMode("history")}
              className={`px-6 py-2.5 rounded-lg text-sm font-bold transition-all ${viewMode === "history" ? "bg-primary text-white shadow-md" : "text-on-surface-variant hover:bg-surface-alt"
                }`}
            >
              History Log
            </button>
            <button
              onClick={() => setViewMode("new-visit")}
              className={`px-6 py-2.5 rounded-lg text-sm font-bold transition-all flex items-center gap-2 ${viewMode === "new-visit"
                ? "bg-emerald-500 text-white shadow-md"
                : "text-emerald-500 hover:bg-emerald-500/10"
                }`}
            >
              <Plus className="w-4 h-4" /> Start Visit
            </button>
          </div>
        </div>

        {/* Patient Profile Card */}
        <div className="bg-surface border border-outline p-8 rounded-[2rem] flex flex-wrap justify-between items-center gap-6 shadow-sm relative overflow-hidden">
          <div className="absolute right-0 top-0 w-64 h-64 bg-primary/5 blur-3xl rounded-full" />
          <div className="relative z-10">
            <h1 className="text-4xl font-black text-on-surface mb-3 flex items-center gap-4">
              <span className="w-12 h-12 bg-primary/10 text-primary rounded-2xl flex items-center justify-center border border-primary/20 shadow-inner">
                {patient.gender === 1 ? "👨" : patient.gender === 2 ? "👩" : "👤"}
              </span>
              {patient.name}
            </h1>
            <div className="flex gap-6 text-on-surface-variant font-medium">
              <span className="flex items-center gap-2">
                <div className="w-2 h-2 rounded-full bg-primary/40" /> {patient.phone}
              </span>
              <span className="flex items-center gap-2">
                <div className="w-2 h-2 rounded-full bg-primary/40" /> DOB:{" "}
                {new Date(patient.dateOfBirth).toLocaleDateString()}
              </span>
            </div>
            {(patient.allergies || patient.chronicDiseases || patient.drugHistory) && (
              <div className="mt-5 flex flex-wrap gap-3">
                {patient.allergies && (
                  <span className="bg-red-500/10 border border-red-500/20 text-red-500 px-4 py-1.5 rounded-xl text-xs font-black uppercase tracking-widest flex items-center gap-2">
                    <Activity className="w-3 h-3" /> Allergies: {patient.allergies}
                  </span>
                )}
                {patient.chronicDiseases && (
                  <span className="bg-orange-500/10 border border-orange-500/20 text-orange-500 px-4 py-1.5 rounded-xl text-xs font-black uppercase tracking-widest">
                    Chronic: {patient.chronicDiseases}
                  </span>
                )}
                {patient.drugHistory && (
                  <span className="bg-blue-500/10 border border-blue-500/20 text-blue-500 px-4 py-1.5 rounded-xl text-xs font-black uppercase tracking-widest">
                    Drugs: {patient.drugHistory}
                  </span>
                )}
              </div>
            )}
          </div>
        </div>

        {/* ─── NEW/EDIT VISIT COMPREHENSIVE FORM ─── */}
        {/* ✅ FIX: Session bar is INSIDE the form, only renders in form mode */}
        {isFormMode && (
          <form onSubmit={handleSubmitVisit} className="space-y-8 animate-fade-in">

            {/* 1. Administrative */}
            <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
              <h2 className="text-xl font-black flex items-center gap-3 text-on-surface border-b border-outline pb-4 mb-6">
                <ClipboardList className="w-6 h-6 text-primary" />{" "}
                {viewMode === "edit-visit" ? "Edit Encounter Details" : "Encounter Details"}
              </h2>
              <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Assign Doctor
                  </label>
                  <select
                    required
                    value={visitData.doctorId}
                    onChange={(e) => setVisitData({ ...visitData, doctorId: e.target.value })}
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt font-bold outline-none focus:border-primary"
                  >
                    <option value="">-- Select Doctor --</option>
                    {doctors.map((d) => (
                      <option key={d.id} value={d.id}>
                        {d.name} ({d.specialty})
                      </option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Visit Type
                  </label>
                  <select
                    value={visitData.visitType}
                    onChange={(e) => setVisitData({ ...visitData, visitType: parseInt(e.target.value) })}
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt font-bold outline-none focus:border-primary"
                  >
                    <option value={1}>Initial Consultation</option>
                    <option value={2}>Follow-Up</option>
                    <option value={3}>Emergency</option>
                    <option value={4}>Routine Checkup</option>
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Date & Time
                  </label>
                  <input
                    required
                    type="datetime-local"
                    value={visitData.visitDate}
                    onChange={(e) => setVisitData({ ...visitData, visitDate: e.target.value })}
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt font-bold outline-none focus:border-primary"
                  />
                </div>
              </div>
              <div className="mt-6">
                <label className="block text-xs font-black text-on-surface-variant uppercase tracking-widest mb-2">
                  Chief Complaint / Symptoms
                </label>
                <textarea
                  rows={2}
                  value={visitData.symptoms}
                  onChange={(e) => setVisitData({ ...visitData, symptoms: e.target.value })}
                  placeholder="Patient's primary symptoms..."
                  className="w-full p-4 border border-outline rounded-xl bg-surface-alt text-on-surface outline-none focus:border-primary font-medium placeholder:text-on-surface-variant/40"
                />
              </div>
            </div>

            {/* 2. Patient Persistent Background */}
            <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
              <h2 className="text-xl font-black flex items-center gap-3 text-on-surface border-b border-outline pb-4 mb-6">
                <ClipboardList className="w-6 h-6 text-slate-400" /> Patient Persistent Background
              </h2>
              <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Allergies
                  </label>
                  <input
                    type="text"
                    value={visitData.allergies}
                    onChange={(e) => setVisitData({ ...visitData, allergies: e.target.value })}
                    placeholder="e.g. Penicillin, Pollen"
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt font-bold outline-none focus:border-primary"
                  />
                </div>
                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Chronic Diseases
                  </label>
                  <input
                    type="text"
                    value={visitData.chronicDiseases}
                    onChange={(e) => setVisitData({ ...visitData, chronicDiseases: e.target.value })}
                    placeholder="e.g. DM, HTN"
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt font-bold outline-none focus:border-primary"
                  />
                </div>
                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Drug History
                  </label>
                  <input
                    type="text"
                    value={visitData.drugHistory}
                    onChange={(e) => setVisitData({ ...visitData, drugHistory: e.target.value })}
                    placeholder="Current medications..."
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt font-bold outline-none focus:border-primary"
                  />
                </div>
              </div>
            </div>

            {/* 3. Vitals */}
            <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
              <h2 className="text-xl font-black flex items-center gap-3 text-on-surface border-b border-outline pb-4 mb-6">
                <Activity className="w-6 h-6 text-rose-500" /> Triage & Vitals
              </h2>
              <div className="grid grid-cols-2 md:grid-cols-4 lg:grid-cols-7 gap-4">
                {[
                  { label: "BP (mmHg)", field: "bloodPressure", placeholder: "120/80" },
                  { label: "Pulse (BPM)", field: "heartRate", placeholder: "72", type: "number" },
                  { label: "Temp (°C)", field: "temperature", placeholder: "37.0", type: "number", step: "0.1" },
                  { label: "PO2 (%)", field: "po2", placeholder: "98", type: "number", step: "0.1" },
                  { label: "RBS (mg/dL)", field: "rbs", placeholder: "110", type: "number", step: "0.1" },
                  { label: "Weight (kg)", field: "weight", placeholder: "70.5", type: "number", step: "0.1" },
                  { label: "Height (cm)", field: "height", placeholder: "175", type: "number", step: "0.1" },
                  { label: "BMI", field: "bmi", placeholder: "22.5", type: "number", step: "0.1", readOnly: true },
                ].map((v) => (
                  <div
                    key={v.field}
                    className={`vital-box transition-all duration-300 ${isVitalDanger(v.field, visitData[v.field])
                      ? "bg-red-50 border-red-200 ring-4 ring-red-500/5 shadow-[0_0_20px_rgba(239,68,68,0.1)]"
                      : "bg-surface-alt border-outline"
                      }`}
                  >
                    <label
                      className={`block text-[10px] font-black uppercase tracking-widest mb-1.5 pl-1 ${isVitalDanger(v.field, visitData[v.field]) ? "text-red-500" : "text-slate-400"
                        }`}
                    >
                      {v.label}
                    </label>
                    <input
                      type={v.type || "text"}
                      step={v.step}
                      placeholder={v.placeholder}
                      value={visitData[v.field]}
                      onChange={(e) => setVisitData((p) => ({ ...p, [v.field]: e.target.value }))}
                      readOnly={v.readOnly}
                      className={`w-full p-3 bg-transparent text-sm font-bold text-on-surface outline-none text-center ${isVitalDanger(v.field, visitData[v.field]) ? "text-red-600 !font-black" : ""
                        } ${v.readOnly ? "cursor-default" : ""}`}
                    />
                  </div>
                ))}
              </div>
            </div>

            {/* 4. Examination & Orders */}
            <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
              <h2 className="text-xl font-black flex items-center gap-3 text-on-surface border-b border-outline pb-4 mb-6">
                <Stethoscope className="w-6 h-6 text-emerald-500" /> Physical Examination & Orders
              </h2>
              <div className="grid grid-cols-1 lg:grid-cols-2 gap-6 mb-8">
                <div className="lg:col-span-2 space-y-8">
                  <div className="flex items-center gap-3 border-b border-outline pb-4">
                    <div className="w-10 h-10 bg-emerald-50 text-emerald-600 rounded-xl flex items-center justify-center border border-emerald-100 shadow-sm">
                      <Stethoscope className="w-5 h-5 transition-transform hover:scale-110" />
                    </div>
                    <div>
                      <h3 className="text-lg font-black text-on-surface">Local Examination (By Systems)</h3>
                      <p className="text-[10px] font-black text-slate-400 uppercase tracking-widest">
                        Comprehensive physiological assessment
                      </p>
                    </div>
                  </div>

                  <div className="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-6">
                    {/* 1. Respiratory */}
                    <div className="system-box bg-blue-50/30 border-blue-100/50">
                      <h4 className="flex items-center gap-2 text-sm font-black text-blue-700 mb-4 px-1">
                        🫁 1. Respiratory System
                      </h4>
                      <div className="space-y-3">
                        {["Inspection", "Palpation", "Percussion", "Auscultation"].map((f) => (
                          <div key={f}>
                            <label className="text-[9px] font-black text-blue-400 uppercase tracking-tighter mb-1 block pl-1">
                              {f}
                            </label>
                            <input
                              type="text"
                              value={visitData[`resp_${f}`]}
                              onChange={(e) => setVisitData({ ...visitData, [`resp_${f}`]: e.target.value })}
                              className="system-input border-blue-100 focus:border-blue-400"
                              placeholder={f === "Auscultation" ? "Breath sounds, wheeze..." : "Findings..."}
                            />
                          </div>
                        ))}
                      </div>
                    </div>

                    {/* 2. Cardiovascular */}
                    <div className="system-box bg-rose-50/30 border-rose-100/50">
                      <h4 className="flex items-center gap-2 text-sm font-black text-rose-700 mb-4 px-1">
                        ❤️ 2. Cardiovascular System
                      </h4>
                      <div className="space-y-3">
                        {["Pulse", "HeartSounds", "Murmurs", "Edema"].map((f) => (
                          <div key={f}>
                            <label className="text-[9px] font-black text-rose-400 uppercase tracking-tighter mb-1 block pl-1">
                              {f.replace(/([A-Z])/g, " $1").trim()}
                            </label>
                            <input
                              type="text"
                              value={visitData[`cvs_${f}`]}
                              onChange={(e) => setVisitData({ ...visitData, [`cvs_${f}`]: e.target.value })}
                              className="system-input border-rose-100 focus:border-rose-400"
                              placeholder="Findings..."
                            />
                          </div>
                        ))}
                      </div>
                    </div>

                    {/* 3. Nervous */}
                    <div className="system-box bg-purple-50/30 border-purple-100/50">
                      <h4 className="flex items-center gap-2 text-sm font-black text-purple-700 mb-4 px-1">
                        🧠 3. Nervous System
                      </h4>
                      <div className="space-y-3">
                        {["Consciousness", "MotorPower", "Sensation", "Reflexes"].map((f) => (
                          <div key={f}>
                            <label className="text-[9px] font-black text-purple-400 uppercase tracking-tighter mb-1 block pl-1">
                              {f.replace(/([A-Z])/g, " $1").trim()}
                            </label>
                            <input
                              type="text"
                              value={visitData[`cns_${f}`]}
                              onChange={(e) => setVisitData({ ...visitData, [`cns_${f}`]: e.target.value })}
                              className="system-input border-purple-100 focus:border-purple-400"
                              placeholder="Findings..."
                            />
                          </div>
                        ))}
                      </div>
                    </div>

                    {/* 4. GIT */}
                    <div className="system-box bg-orange-50/30 border-orange-100/50">
                      <h4 className="flex items-center gap-2 text-sm font-black text-orange-700 mb-4 px-1">
                        🍽️ 4. Gastrointestinal
                      </h4>
                      <div className="space-y-3">
                        {["Inspection", "Palpation", "Percussion", "Auscultation"].map((f) => (
                          <div key={f}>
                            <label className="text-[9px] font-black text-orange-400 uppercase tracking-tighter mb-1 block pl-1">
                              {f}
                            </label>
                            <input
                              type="text"
                              value={visitData[`git_${f}`]}
                              onChange={(e) => setVisitData({ ...visitData, [`git_${f}`]: e.target.value })}
                              className="system-input border-orange-100 focus:border-orange-400"
                              placeholder="Findings..."
                            />
                          </div>
                        ))}
                      </div>
                    </div>

                    {/* 5. Musculoskeletal */}
                    <div className="system-box bg-amber-50/30 border-amber-100/50">
                      <h4 className="flex items-center gap-2 text-sm font-black text-amber-700 mb-4 px-1">
                        🦴 5. Musculoskeletal
                      </h4>
                      <div className="space-y-3">
                        {["Swelling", "Tenderness", "Rom", "Deformity"].map((f) => (
                          <div key={f}>
                            <label className="text-[9px] font-black text-amber-400 uppercase tracking-tighter mb-1 block pl-1">
                              {f === "Rom" ? "Range of Motion" : f}
                            </label>
                            <input
                              type="text"
                              value={visitData[`msk_${f}`]}
                              onChange={(e) => setVisitData({ ...visitData, [`msk_${f}`]: e.target.value })}
                              className="system-input border-amber-100 focus:border-amber-400"
                              placeholder="Findings..."
                            />
                          </div>
                        ))}
                      </div>
                    </div>

                    {/* 6. Skin */}
                    <div className="system-box bg-emerald-50/30 border-emerald-100/50">
                      <h4 className="flex items-center gap-2 text-sm font-black text-emerald-700 mb-4 px-1">
                        🧴 6. Skin & Dermatology
                      </h4>
                      <div className="space-y-3">
                        {["Rash", "Ulcers", "Pigmentation", "Infection"].map((f) => (
                          <div key={f}>
                            <label className="text-[9px] font-black text-emerald-400 uppercase tracking-tighter mb-1 block pl-1">
                              {f}
                            </label>
                            <input
                              type="text"
                              value={visitData[`skin_${f}`]}
                              onChange={(e) => setVisitData({ ...visitData, [`skin_${f}`]: e.target.value })}
                              className="system-input border-emerald-100 focus:border-emerald-400"
                              placeholder="Findings..."
                            />
                          </div>
                        ))}
                      </div>
                    </div>
                  </div>
                </div>

                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    General Examination Findings
                  </label>
                  <textarea
                    rows={3}
                    value={visitData.generalExamination}
                    onChange={(e) => setVisitData({ ...visitData, generalExamination: e.target.value })}
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt outline-none focus:border-primary font-medium shadow-inner"
                    placeholder="Overall clinical state, orientation, etc."
                  />
                </div>
                <div>
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Other Examination Notes
                  </label>
                  <textarea
                    rows={3}
                    value={visitData.localExamination}
                    onChange={(e) => setVisitData({ ...visitData, localExamination: e.target.value })}
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt outline-none focus:border-primary font-medium shadow-inner"
                    placeholder="Any system findings not covered above..."
                  />
                </div>
                <div className="lg:col-span-2">
                  <label className="block text-xs font-black text-slate-400 uppercase tracking-widest mb-2">
                    Clinical Progress Notes
                  </label>
                  <textarea
                    rows={4}
                    value={visitData.notes}
                    onChange={(e) => setVisitData({ ...visitData, notes: e.target.value })}
                    className="w-full p-4 border border-outline rounded-xl bg-surface-alt outline-none focus:border-primary font-medium"
                  />
                </div>
              </div>

              {/* Lab & Imaging Orders */}
              <div className="grid grid-cols-1 lg:grid-cols-2 gap-8 pt-8 border-t border-outline">
                {/* Lab Orders */}
                <div>
                  <div className="flex justify-between items-center mb-4">
                    <h3 className="text-sm font-black text-slate-500 uppercase tracking-widest flex items-center gap-2">
                      <Beaker className="w-4 h-4" /> Lab Orders
                    </h3>
                    <button
                      type="button"
                      onClick={addLabOrderRow}
                      className="text-emerald-600 bg-emerald-50 hover:bg-emerald-100 p-1.5 rounded-lg transition-colors"
                    >
                      <Plus className="w-4 h-4" />
                    </button>
                  </div>
                  <div className="space-y-3">
                    {visitData.labOrders.map((lab, index) => (
                      <div
                        key={index}
                        className="flex gap-2 items-center bg-surface-alt p-2 pr-3 rounded-xl border border-outline"
                      >
                        <input
                          type="text"
                          placeholder="Test Name (e.g. CBC)"
                          value={lab.testName}
                          onChange={(e) => updateLabOrder(index, "testName", e.target.value)}
                          className="w-full p-2 bg-surface text-on-surface rounded-lg text-sm font-bold border border-outline outline-none focus:border-primary"
                        />
                        <button
                          type="button"
                          onClick={() => removeLabOrder(index)}
                          className="p-2 text-red-500 hover:text-red-600 transition-colors"
                        >
                          <Trash2 className="w-4 h-4" />
                        </button>
                      </div>
                    ))}
                    {visitData.labOrders.length === 0 && (
                      <p className="text-xs font-bold text-on-surface-variant py-2 italic">
                        No labs ordered at this moment.
                      </p>
                    )}
                  </div>
                </div>

                {/* Imaging Orders */}
                <div>
                  <div className="flex justify-between items-center mb-4">
                    <h3 className="text-sm font-black text-on-surface-variant uppercase tracking-widest flex items-center gap-2">
                      <ImageIcon className="w-4 h-4" /> Imaging Orders
                    </h3>
                    <button
                      type="button"
                      onClick={addImagingRow}
                      className="text-emerald-500 bg-emerald-500/10 hover:bg-emerald-500/20 p-1.5 rounded-lg transition-colors"
                    >
                      <Plus className="w-4 h-4" />
                    </button>
                  </div>
                  <div className="space-y-4">
                    {visitData.imagingOrders.map((img, index) => (
                      <div
                        key={index}
                        className="bg-surface-alt p-4 rounded-2xl border border-outline relative group/row"
                      >
                        <button
                          type="button"
                          onClick={() => removeImaging(index)}
                          className="absolute -top-2 -right-2 p-1.5 bg-red-50 text-red-500 rounded-lg border border-red-100 opacity-0 group-hover/row:opacity-100 transition-all shadow-sm z-10"
                        >
                          <X className="w-3 h-3" />
                        </button>
                        <div className="flex gap-3">
                          <input
                            type="text"
                            placeholder="Type (e.g. MRI)"
                            value={img.imagingType}
                            onChange={(e) => updateImaging(index, "imagingType", e.target.value)}
                            className="w-1/2 p-2 bg-surface text-on-surface rounded-lg text-sm font-bold border border-outline outline-none focus:border-primary"
                          />
                          <input
                            type="text"
                            placeholder="Body Part"
                            value={img.bodyPart}
                            onChange={(e) => updateImaging(index, "bodyPart", e.target.value)}
                            className="w-1/2 p-2 bg-surface text-on-surface rounded-lg text-sm font-bold border border-outline outline-none focus:border-primary"
                          />
                        </div>
                      </div>
                    ))}
                    {visitData.imagingOrders.length === 0 && (
                      <p className="text-xs font-bold text-on-surface-variant py-2 italic opacity-50">
                        No imaging attachments.
                      </p>
                    )}
                  </div>
                </div>
              </div>
            </div>

            {/* 5. Diagnostic Results */}
            <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
              <div className="flex justify-between items-center border-b border-outline pb-4 mb-6">
                <h2 className="text-xl font-black flex items-center gap-3 text-on-surface">
                  <FileSearch className="w-6 h-6 text-orange-500" /> Test Results
                </h2>
                <button
                  type="button"
                  onClick={addResultRow}
                  className="text-orange-600 bg-orange-50 hover:bg-orange-100 p-2 rounded-xl transition-colors"
                >
                  <Plus className="w-5 h-5" />
                </button>
              </div>
              <div className="space-y-4">
                {visitData.results.map((r, index) => (
                  <div
                    key={index}
                    className="flex flex-col md:flex-row gap-6 bg-surface-alt p-6 border border-outline rounded-[2rem] relative group/result shadow-sm hover:shadow-md transition-all"
                  >
                    <button
                      type="button"
                      onClick={() => removeResult(index)}
                      className="absolute top-4 right-4 p-2 text-red-300 hover:text-red-500 hover:bg-red-50 rounded-xl transition-all opacity-0 group-hover/result:opacity-100 z-10"
                    >
                      <Trash2 className="w-4 h-4" />
                    </button>
                    <div className="flex-1 space-y-4">
                      <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
                        <div>
                          <label className="block text-[10px] font-black text-slate-400 uppercase tracking-widest mb-1.5 pl-1">
                            Lab Findings
                          </label>
                          <textarea
                            rows={2}
                            placeholder="Values / Interpretations"
                            value={r.labResult}
                            onChange={(e) => updateResult(index, "labResult", e.target.value)}
                            className="w-full p-4 border border-outline rounded-2xl bg-surface text-on-surface text-sm font-medium outline-none focus:border-primary transition-all shadow-inner"
                          />
                        </div>
                        <div>
                          <label className="block text-[10px] font-black text-slate-400 uppercase tracking-widest mb-1.5 pl-1">
                            Imaging Impression
                          </label>
                          <textarea
                            rows={2}
                            placeholder="Findings / Impressions"
                            value={r.imagingResult}
                            onChange={(e) => updateResult(index, "imagingResult", e.target.value)}
                            className="w-full p-4 border border-outline rounded-2xl bg-surface text-on-surface text-sm font-medium outline-none focus:border-primary transition-all shadow-inner"
                          />
                        </div>
                        <div>
                          <label className="block text-[10px] font-black text-slate-400 uppercase tracking-widest mb-1.5 pl-1">
                            Other Info
                          </label>
                          <textarea
                            rows={2}
                            placeholder="External / Misc"
                            value={r.otherResult}
                            onChange={(e) => updateResult(index, "otherResult", e.target.value)}
                            className="w-full p-4 border border-outline rounded-2xl bg-surface text-on-surface text-sm font-medium outline-none focus:border-primary transition-all shadow-inner"
                          />
                        </div>
                      </div>
                    </div>
                    <div className="w-full md:w-64 flex flex-col gap-3 justify-center border-l border-outline/50 pl-6 border-dashed">
                      <label className="flex flex-col items-center justify-center gap-3 p-6 border-2 border-dashed border-outline rounded-3xl cursor-pointer hover:bg-primary/5 hover:border-primary/30 transition-all group/upload relative overflow-hidden h-full min-h-[120px]">
                        {r.imageData || r.imageUrl ? (
                          <div className="absolute inset-0 w-full h-full">
                            <img
                              src={r.imageUrl ? getFileUrl(r.imageUrl) : r.imageData}
                              alt="Result Preview"
                              className="w-full h-full object-cover"
                            />
                            <div className="absolute inset-0 bg-black/40 flex items-center justify-center opacity-0 group-hover/upload:opacity-100 transition-opacity">
                              <ImageIcon className="w-8 h-8 text-white animate-bounce" />
                            </div>
                          </div>
                        ) : (
                          <>
                            <div className="w-12 h-12 bg-slate-50 rounded-2xl flex items-center justify-center border border-outline group-hover/upload:scale-110 transition-transform">
                              <Plus className="w-6 h-6 text-slate-400" />
                            </div>
                            <span className="text-[10px] font-black text-slate-400 uppercase tracking-widest">
                              Attach Visual
                            </span>
                          </>
                        )}
                        <input
                          type="file"
                          accept="image/*"
                          className="hidden"
                          onChange={(e) => handleResultFileChange(index, e.target.files[0])}
                        />
                      </label>
                      {(r.imageData || r.imageUrl) && (
                        <button
                          type="button"
                          onClick={() => {
                            updateResult(index, "imageData", null);
                            updateResult(index, "imageUrl", null);
                          }}
                          className="text-[10px] font-black text-red-500 uppercase tracking-widest hover:text-red-600 transition-colors flex items-center justify-center gap-2"
                        >
                          <Trash2 className="w-3 h-3" /> Remove Image
                        </button>
                      )}
                    </div>
                  </div>
                ))}
                {visitData.results.length === 0 && (
                  <p className="text-sm font-bold text-slate-400 text-center py-4">
                    No results recorded during this visit.
                  </p>
                )}
              </div>
            </div>

            {/* 6. Diagnosis & Rx */}
            <div className="grid grid-cols-1 lg:grid-cols-2 gap-8">
              {/* Diagnoses */}
              <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
                <div className="flex justify-between items-center border-b border-outline pb-4 mb-6">
                  <h2 className="text-xl font-black flex items-center gap-3 text-red-500">
                    <CheckCircle2 className="w-6 h-6" /> Assessment / Diagnosis (Critical)
                  </h2>
                  <button
                    type="button"
                    onClick={addDiagnosisRow}
                    className="text-red-600 bg-red-50 hover:bg-red-100 p-2 rounded-xl transition-colors"
                  >
                    <Plus className="w-5 h-5" />
                  </button>
                </div>
                <div className="space-y-3">
                  {visitData.diagnoses.map((diag, index) => (
                    <div
                      key={index}
                      className="flex gap-4 items-end bg-surface-alt p-4 border border-outline rounded-[1.5rem] shadow-sm relative group/row"
                    >
                      <ICDAutoComplete
                        code={diag.icd10Code}
                        description={diag.description}
                        onChangeCode={(val) => updateDiagnosis(index, "icd10Code", val)}
                        onChangeDesc={(val) => updateDiagnosis(index, "description", val)}
                      />
                      <button
                        type="button"
                        onClick={() => removeDiagnosis(index)}
                        className="p-3 text-red-400 hover:text-white hover:bg-red-500 rounded-xl transition-all active:scale-90 mb-0.5"
                      >
                        <Trash2 className="w-5 h-5" />
                      </button>
                    </div>
                  ))}
                  {visitData.diagnoses.length === 0 && (
                    <p className="text-sm font-bold text-slate-400 text-center py-4">No diagnoses recorded.</p>
                  )}
                </div>
              </div>

              {/* Prescriptions */}
              <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
                <div className="flex justify-between items-center border-b border-outline pb-4 mb-6">
                  <h2 className="text-xl font-black flex items-center gap-3 text-on-surface">
                    <Pill className="w-6 h-6 text-blue-500" /> Prescriptions & Rx
                  </h2>
                  <button
                    type="button"
                    onClick={addPrescriptionRow}
                    className="text-blue-600 bg-blue-50 hover:bg-blue-100 p-2 rounded-xl transition-colors"
                  >
                    <Plus className="w-5 h-5" />
                  </button>
                </div>
                <div className="space-y-4">
                  {visitData.prescriptions.map((rx, index) => (
                    <div
                      key={index}
                      className="flex flex-col gap-3 bg-surface-alt p-4 border border-outline rounded-2xl relative"
                    >
                      <button
                        type="button"
                        onClick={() => removePrescription(index)}
                        className="absolute top-4 right-4 p-2 text-red-400 hover:text-red-500 hover:bg-red-50 rounded-lg transition-colors"
                      >
                        <Trash2 className="w-4 h-4" />
                      </button>
                      <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4 pr-10">
                        <div className="md:col-span-2 lg:col-span-2">
                          <label className="block text-[10px] font-black text-on-surface-variant/40 uppercase tracking-widest mb-1.5 pl-1">
                            Medication Name
                          </label>
                          <input
                            type="text"
                            placeholder="e.g. Amoxicillin"
                            value={rx.medicationName}
                            onChange={(e) => updatePrescription(index, "medicationName", e.target.value)}
                            className="w-full p-3 border border-outline rounded-xl bg-surface text-on-surface text-sm font-bold outline-none focus:border-primary hover:border-primary/30 transition-all"
                          />
                        </div>
                        <div>
                          <label className="block text-[10px] font-black text-on-surface-variant/40 uppercase tracking-widest mb-1.5 pl-1">
                            Dosage
                          </label>
                          <input
                            type="text"
                            placeholder="e.g. 500mg"
                            value={rx.dosage}
                            onChange={(e) => updatePrescription(index, "dosage", e.target.value)}
                            className="w-full p-3 border border-outline rounded-xl bg-surface text-on-surface text-sm font-bold outline-none focus:border-primary hover:border-primary/30 transition-all"
                          />
                        </div>
                        <div>
                          <label className="block text-[10px] font-black text-on-surface-variant/40 uppercase tracking-widest mb-1.5 pl-1">
                            Duration
                          </label>
                          <input
                            type="text"
                            placeholder="e.g. 5 Days"
                            value={rx.duration}
                            onChange={(e) => updatePrescription(index, "duration", e.target.value)}
                            className="w-full p-3 border border-outline rounded-xl bg-surface text-on-surface text-sm font-bold outline-none focus:border-primary hover:border-primary/30 transition-all"
                          />
                        </div>
                        <div className="md:col-span-2 lg:col-span-4">
                          <label className="block text-[10px] font-black text-on-surface-variant/40 uppercase tracking-widest mb-1.5 pl-1">
                            Administration Instructions
                          </label>
                          <input
                            type="text"
                            placeholder="e.g. 1 Tab 3x/day after food"
                            value={rx.instructions}
                            onChange={(e) => updatePrescription(index, "instructions", e.target.value)}
                            className="w-full p-3 border border-outline rounded-xl bg-surface text-on-surface text-sm font-bold outline-none focus:border-primary hover:border-primary/30 transition-all"
                          />
                        </div>
                      </div>
                    </div>
                  ))}
                  {visitData.prescriptions.length === 0 && (
                    <p className="text-sm font-bold text-on-surface-variant text-center py-4">
                      No medications prescribed.
                    </p>
                  )}
                </div>
              </div>
            </div>

            {/* ✅ FIX: Sticky Bottom Bar — inside <form>, only visible in form mode */}
            <div className="sticky bottom-0 left-0 right-0 z-[60] -mx-4 lg:-mx-10 mt-12 bg-surface/95 backdrop-blur-xl border-t border-outline p-6 shadow-[0_-20px_50px_rgba(0,0,0,0.15)] flex justify-center animate-in slide-in-from-bottom-5 duration-500">
              <div className="max-w-[1200px] w-full flex flex-col md:flex-row gap-4 items-center justify-between px-4">
                <div className="flex items-center gap-3">
                  <div className="w-2 h-2 rounded-full bg-emerald-500 animate-pulse" />
                  <p className="text-on-surface-variant font-bold text-xs uppercase tracking-widest opacity-60">
                    Session active • Review before saving
                  </p>
                </div>
                <div className="flex gap-4 w-full md:w-auto">
                  <button
                    type="button"
                    onClick={() => setViewMode("history")}
                    disabled={submitting}
                    className="px-10 py-4 font-black flex-[0.4] md:flex-none text-on-surface-variant bg-surface-alt border border-outline hover:bg-surface-container rounded-2xl transition-all tracking-tight active:scale-95 disabled:opacity-50"
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    disabled={submitting}
                    className="px-12 py-4 font-black flex-1 md:flex-none text-white bg-emerald-500 hover:bg-emerald-600 rounded-2xl transition-all shadow-xl shadow-emerald-500/30 active:scale-95 flex items-center justify-center gap-3 tracking-tight text-lg disabled:opacity-50"
                  >
                    {submitting ? (
                      <div className="w-6 h-6 border-4 border-white/30 border-t-white rounded-full animate-spin" />
                    ) : (
                      <Save className="w-6 h-6" />
                    )}
                    {submitting
                      ? "Saving Record..."
                      : viewMode === "edit-visit"
                        ? "Update Record"
                        : "Commit Record & Save"}
                  </button>
                </div>
              </div>
            </div>
          </form>
        )}

        {/* ─── HISTORY LOG VIEW ─── */}
        {viewMode === "history" && (
          <div className="space-y-6 animate-fade-in">
            {visits.length === 0 ? (
              <div className="bg-surface-alt border border-outline p-16 text-center rounded-[3rem] text-slate-400 font-bold flex flex-col items-center gap-4">
                <div className="w-20 h-20 bg-surface rounded-full flex items-center justify-center shadow-sm">
                  <FileText className="w-8 h-8 text-primary opacity-50" />
                </div>
                No visit logs recorded in the system.
              </div>
            ) : (
              visits.map((v) => (
                <div
                  key={v.id}
                  className="bg-surface border border-outline p-6 lg:p-8 rounded-[2rem] flex flex-col lg:flex-row gap-6 shadow-sm hover:border-primary/30 transition-all group"
                >
                  <div className="flex-1">
                    <div className="flex items-center gap-4 border-b border-outline pb-4 mb-4">
                      <div className="w-12 h-12 bg-primary/5 rounded-2xl flex items-center justify-center text-primary font-black">
                        {new Date(v.visitDate).getDate()}
                      </div>
                      <div className="flex-1">
                        <h3 className="font-black text-xl text-on-surface group-hover:text-primary transition-colors">
                          {new Date(v.visitDate).toLocaleDateString()} -{" "}
                          {v.visitType === 1
                            ? "Initial"
                            : v.visitType === 2
                              ? "Follow-Up"
                              : v.visitType === 3
                                ? "Emergency"
                                : "Routine"}
                        </h3>
                        <p className="text-sm font-bold text-slate-400 mt-1 uppercase tracking-widest text-[10px]">
                          Doc ID: {v.doctorId.substring(0, 8)}
                        </p>
                      </div>
                    </div>
                    <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4 text-sm font-medium">
                      <div className="bg-surface-alt p-4 rounded-2xl border border-outline/50">
                        <strong className="block text-primary uppercase text-[10px] tracking-widest font-black mb-2 flex items-center gap-2">
                          <Activity className="w-3 h-3" /> Complaint
                        </strong>
                        <p className="line-clamp-2">{v.symptoms || "None recorded"}</p>
                      </div>
                      <div className="bg-surface-alt p-4 rounded-2xl border border-outline/50">
                        <strong className="block text-primary uppercase text-[10px] tracking-widest font-black mb-2 flex items-center gap-2">
                          <FileSearch className="w-3 h-3" /> Diagnoses
                        </strong>
                        <div className="flex flex-wrap gap-1.5 mt-1">
                          {v.diagnoses?.map((d, i) => <DiagnosisPill key={i} diagnosis={d} />)}
                          {(!v.diagnoses || v.diagnoses.length === 0) && (
                            <p className="text-xs italic opacity-40">N/A</p>
                          )}
                        </div>
                      </div>
                      <div className="bg-surface-alt p-4 rounded-2xl border border-outline/50">
                        <strong className="block text-primary uppercase text-[10px] tracking-widest font-black mb-2 flex items-center gap-2">
                          <Pill className="w-3 h-3" /> Prescriptions
                        </strong>
                        <p className="text-xs font-bold text-on-surface truncate">
                          {v.prescriptions?.map((p) => p.medicationName).join(", ") || "N/A"}
                        </p>
                      </div>
                      <div className="bg-surface-alt p-4 rounded-2xl border border-outline/50">
                        <strong className="block text-primary uppercase text-[10px] tracking-widest font-black mb-2 flex items-center gap-2">
                          <ImageIcon className="w-3 h-3" /> Attachments
                        </strong>
                        <p className="text-[10px] opacity-70 font-black uppercase text-indigo-600">
                          {v.imagingOrders?.some((io) => io.imageUrl || io.imageData) ? (
                            <span className="flex items-center gap-1">
                              <ImageIcon className="w-3 h-3" /> Images Attached
                            </span>
                          ) : (
                            "No attachments"
                          )}
                        </p>
                      </div>
                    </div>
                  </div>
                  <div className="shrink-0 flex items-center gap-3">
                    <button
                      onClick={() => openFullChart(v.id)}
                      disabled={loadingChart}
                      className="flex-1 lg:flex-none text-primary bg-primary/5 hover:bg-primary/10 px-5 py-4 rounded-2xl font-black text-[13px] transition-all flex items-center justify-center gap-2 border border-primary/10 disabled:opacity-50"
                    >
                      <FileText className="w-4 h-4" /> {loadingChart ? "Loading..." : "Chart"}
                    </button>
                    <button
                      onClick={() => openEditVisit(v.id)}
                      disabled={loadingChart}
                      className="flex-1 lg:flex-none text-blue-600 bg-blue-50 hover:bg-blue-100 px-5 py-4 rounded-2xl font-black text-[13px] transition-all flex items-center justify-center gap-2 border border-blue-100 disabled:opacity-50"
                    >
                      <Edit className="w-4 h-4" /> Edit
                    </button>
                    <button
                      onClick={() => handleDeleteVisit(v.id)}
                      className="flex-1 lg:flex-none text-red-500 bg-red-50 hover:bg-red-100 px-5 py-4 rounded-2xl font-black text-[13px] transition-all flex items-center justify-center border border-red-100"
                    >
                      <Trash2 className="w-4 h-4" />
                    </button>
                  </div>
                </div>
              ))
            )}
          </div>
        )}

        {/* ─── FULL CHART DETAIL VIEW ─── */}
        {viewMode === "chart-detail" && selectedVisit && (
          <div className="space-y-8 animate-fade-in">
            <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
              <button
                onClick={() => setViewMode("history")}
                className="mb-6 flex items-center gap-2 text-slate-400 hover:text-primary transition-colors font-bold bg-surface-alt px-4 py-2 border border-outline rounded-xl hover:shadow-sm w-fit"
              >
                <ArrowLeft className="w-4 h-4" /> Back to History Log
              </button>

              <h2 className="text-2xl font-black text-on-surface mb-6 border-b border-outline pb-4 flex items-center gap-3">
                <ClipboardList className="w-6 h-6 text-primary" /> Comprehensive Visit Chart
              </h2>

              <div className="grid grid-cols-1 lg:grid-cols-2 gap-8">
                {/* Encounter Info */}
                <div className="space-y-4 bg-surface-alt p-6 rounded-[2rem] border border-outline">
                  <h3 className="font-black text-slate-700">Encounter Details</h3>
                  <p className="text-sm">
                    <strong>Date:</strong> {new Date(selectedVisit.visitDate).toLocaleString()}
                  </p>
                  <p className="text-sm">
                    <strong>Type:</strong>{" "}
                    {selectedVisit.visitType === 1
                      ? "Initial"
                      : selectedVisit.visitType === 2
                        ? "Follow-Up"
                        : selectedVisit.visitType === 3
                          ? "Emergency"
                          : "Routine"}
                  </p>
                  <p className="text-sm">
                    <strong>Symptoms:</strong> {selectedVisit.symptoms || "None"}
                  </p>
                  <p className="text-sm">
                    <strong>Notes:</strong> {selectedVisit.notes || "None"}
                  </p>
                </div>

                {/* Vitals */}
                <div className="space-y-4 bg-surface-alt p-6 rounded-[2rem] border border-outline">
                  <h3 className="font-black text-rose-600 flex items-center gap-2">
                    <Activity className="w-5 h-5" /> Vitals
                  </h3>
                  {selectedVisit.vitals ? (
                    <div className="grid grid-cols-2 gap-4 text-sm">
                      <p><strong>BP:</strong> {selectedVisit.vitals.bloodPressure || "-"}</p>
                      <p><strong>HR:</strong> {selectedVisit.vitals.heartRate || "-"}</p>
                      <p><strong>Temp:</strong> {selectedVisit.vitals.temperature || "-"}</p>
                      <p><strong>PO2:</strong> {selectedVisit.vitals.po2 || "-"}</p>
                      <p><strong>RBS:</strong> {selectedVisit.vitals.rbs || "-"}</p>
                      <p><strong>Weight:</strong> {selectedVisit.vitals.weight || "-"}</p>
                      <p><strong>Height:</strong> {selectedVisit.vitals.height || "-"}</p>
                      <p>
                        <strong>BMI:</strong>{" "}
                        <span
                          className={
                            isVitalDanger("bmi", selectedVisit.vitals.bmi) ? "text-red-600 font-black" : ""
                          }
                        >
                          {selectedVisit.vitals.bmi || "-"}
                        </span>
                      </p>
                    </div>
                  ) : (
                    <p className="text-sm text-slate-500">No vitals officially recorded.</p>
                  )}
                </div>

                {/* Examination */}
                <div className="lg:col-span-2 space-y-4 bg-surface-alt p-6 rounded-[2rem] border border-outline">
                  <h3 className="font-black text-emerald-600 flex items-center gap-2">
                    <Stethoscope className="w-5 h-5" /> Physical Examination
                  </h3>
                  {selectedVisit.examination ? (
                    <div className="space-y-2 text-sm">
                      <p><strong>General:</strong> {selectedVisit.examination.generalExamination || "-"}</p>
                      <p><strong>Local:</strong> {selectedVisit.examination.localExamination || "-"}</p>
                      <p><strong>Notes:</strong> {selectedVisit.examination.physicalNotes || "-"}</p>
                      {/* Systems summary */}
                      {(selectedVisit.examination.resp_Inspection ||
                        selectedVisit.examination.resp_Auscultation) && (
                          <p>
                            <strong>Respiratory:</strong>{" "}
                            {[
                              selectedVisit.examination.resp_Inspection,
                              selectedVisit.examination.resp_Palpation,
                              selectedVisit.examination.resp_Percussion,
                              selectedVisit.examination.resp_Auscultation,
                            ]
                              .filter(Boolean)
                              .join(" | ")}
                          </p>
                        )}
                      {(selectedVisit.examination.cvs_Pulse || selectedVisit.examination.cvs_HeartSounds) && (
                        <p>
                          <strong>CVS:</strong>{" "}
                          {[
                            selectedVisit.examination.cvs_Pulse,
                            selectedVisit.examination.cvs_HeartSounds,
                            selectedVisit.examination.cvs_Murmurs,
                            selectedVisit.examination.cvs_Edema,
                          ]
                            .filter(Boolean)
                            .join(" | ")}
                        </p>
                      )}
                      {(selectedVisit.examination.cns_Consciousness ||
                        selectedVisit.examination.cns_MotorPower) && (
                          <p>
                            <strong>CNS:</strong>{" "}
                            {[
                              selectedVisit.examination.cns_Consciousness,
                              selectedVisit.examination.cns_MotorPower,
                              selectedVisit.examination.cns_Sensation,
                              selectedVisit.examination.cns_Reflexes,
                            ]
                              .filter(Boolean)
                              .join(" | ")}
                          </p>
                        )}
                      {(selectedVisit.examination.git_Inspection ||
                        selectedVisit.examination.git_Palpation) && (
                          <p>
                            <strong>GIT:</strong>{" "}
                            {[
                              selectedVisit.examination.git_Inspection,
                              selectedVisit.examination.git_Palpation,
                              selectedVisit.examination.git_Percussion,
                              selectedVisit.examination.git_Auscultation,
                            ]
                              .filter(Boolean)
                              .join(" | ")}
                          </p>
                        )}
                      {(selectedVisit.examination.msk_Swelling || selectedVisit.examination.msk_Tenderness) && (
                        <p>
                          <strong>MSK:</strong>{" "}
                          {[
                            selectedVisit.examination.msk_Swelling,
                            selectedVisit.examination.msk_Tenderness,
                            selectedVisit.examination.msk_Rom,
                            selectedVisit.examination.msk_Deformity,
                          ]
                            .filter(Boolean)
                            .join(" | ")}
                        </p>
                      )}
                      {(selectedVisit.examination.skin_Rash || selectedVisit.examination.skin_Ulcers) && (
                        <p>
                          <strong>Skin:</strong>{" "}
                          {[
                            selectedVisit.examination.skin_Rash,
                            selectedVisit.examination.skin_Ulcers,
                            selectedVisit.examination.skin_Pigmentation,
                            selectedVisit.examination.skin_Infection,
                          ]
                            .filter(Boolean)
                            .join(" | ")}
                        </p>
                      )}
                    </div>
                  ) : (
                    <p className="text-sm text-slate-500">No physical examination formally charted.</p>
                  )}
                </div>

                {/* Diagnoses */}
                <div className="space-y-4 bg-surface-alt p-6 rounded-[2rem] border border-outline">
                  <h3 className="font-black text-purple-600 flex items-center gap-2">
                    <CheckCircle2 className="w-5 h-5" /> Diagnoses
                  </h3>
                  <div className="flex flex-wrap gap-1.5 mt-1">
                    {selectedVisit.diagnoses?.map((d, i) => <DiagnosisPill key={i} diagnosis={d} />)}
                    {(!selectedVisit.diagnoses || selectedVisit.diagnoses.length === 0) && (
                      <p className="text-sm text-slate-500 italic">No active diagnoses mapped.</p>
                    )}
                  </div>
                </div>

                {/* Lab & Imaging Orders */}
                <div className="lg:col-span-2 space-y-4 bg-surface-alt p-6 rounded-[2rem] border border-outline">
                  <h3 className="font-black text-indigo-600 flex items-center gap-2">
                    <Beaker className="w-5 h-5" /> Laboratory & Imaging Orders
                  </h3>
                  <div className="grid grid-cols-1 md:grid-cols-2 gap-8 font-medium">
                    <div>
                      <strong className="text-[10px] uppercase tracking-widest font-black text-slate-400 block mb-3">
                        Requested Lab Tests
                      </strong>
                      <ul className="space-y-2">
                        {selectedVisit.labOrders?.map((l, i) => (
                          <li
                            key={i}
                            className="flex items-center gap-3 bg-surface p-3 rounded-xl border border-outline/50 text-sm font-bold"
                          >
                            <div className="w-1.5 h-1.5 rounded-full bg-indigo-400" /> {l.testName}
                          </li>
                        ))}
                        {(!selectedVisit.labOrders || selectedVisit.labOrders.length === 0) && (
                          <li className="text-slate-400 text-sm italic">None ordered</li>
                        )}
                      </ul>
                    </div>
                    <div>
                      <strong className="text-[10px] uppercase tracking-widest font-black text-slate-400 block mb-3">
                        Imaging & Attachments
                      </strong>
                      <div className="space-y-4">
                        {selectedVisit.imagingOrders?.map((o, i) => (
                          <div key={i} className="bg-surface p-4 rounded-2xl border border-outline/50 ring-1 ring-black/5">
                            <div className="flex justify-between items-start mb-2">
                              <p className="font-black text-sm">{o.imagingType}</p>
                              <span className="text-[10px] bg-indigo-50 text-indigo-500 px-2 py-0.5 rounded-full font-black uppercase tracking-tighter">
                                {o.bodyPart}
                              </span>
                            </div>
                            {(o.imageUrl || o.imageData) && (
                              <div className="mt-2 rounded-xl overflow-hidden border border-indigo-100 bg-white aspect-square w-full shadow-sm max-w-[150px]">
                                <img
                                  src={o.imageUrl ? getFileUrl(o.imageUrl) : o.imageData}
                                  alt="Imaging"
                                  className="w-full h-full object-cover"
                                />
                              </div>
                            )}
                          </div>
                        ))}
                        {(!selectedVisit.imagingOrders || selectedVisit.imagingOrders.length === 0) && (
                          <p className="text-slate-400 text-sm italic">None ordered</p>
                        )}
                      </div>
                    </div>
                  </div>
                </div>

                {/* Diagnostic Results */}
                <div className="lg:col-span-2 space-y-4 bg-surface-alt p-6 rounded-[2rem] border border-outline">
                  <h3 className="font-black text-orange-600 flex items-center gap-2">
                    <FileSearch className="w-5 h-5" /> Diagnostic Results
                  </h3>
                  {selectedVisit.results && selectedVisit.results.length > 0 ? (
                    <div className="grid grid-cols-1 gap-4">
                      {selectedVisit.results.map((r, i) => (
                        <div
                          key={i}
                          className="bg-white/50 p-4 rounded-xl border border-outline/50 grid grid-cols-1 md:grid-cols-3 gap-4 text-sm font-medium"
                        >
                          <div>
                            <strong className="text-primary block mb-1 uppercase text-[10px] tracking-widest font-black">
                              Lab Result
                            </strong>
                            <p className="text-on-surface line-clamp-3">{r.labResult || "-"}</p>
                          </div>
                          <div>
                            <strong className="text-primary block mb-1 uppercase text-[10px] tracking-widest font-black">
                              Imaging Report
                            </strong>
                            <p className="text-on-surface line-clamp-3">{r.imagingResult || "-"}</p>
                          </div>
                          <div>
                            <strong className="text-primary block mb-1 uppercase text-[10px] tracking-widest font-black">
                              Other
                            </strong>
                            <p className="text-on-surface line-clamp-3">{r.otherResult || "-"}</p>
                          </div>
                        </div>
                      ))}
                    </div>
                  ) : (
                    <p className="text-sm text-slate-500 italic">No diagnostic results recorded.</p>
                  )}
                </div>

                {/* Prescriptions */}
                <div className="space-y-4 bg-surface-alt p-6 rounded-[2rem] border border-outline">
                  <h3 className="font-black text-blue-600 flex items-center gap-2">
                    <Pill className="w-5 h-5" /> Prescriptions
                  </h3>
                  <ul className="list-disc pl-5 space-y-3 text-sm">
                    {selectedVisit.prescriptions?.map((p, i) => (
                      <li key={i} className="text-on-surface">
                        <strong>{p.medicationName}</strong>: {p.dosage} for {p.duration} <br />
                        <span className="text-on-surface-variant font-medium text-xs">
                          {p.instructions || "No special instructions"}
                        </span>
                      </li>
                    ))}
                    {(!selectedVisit.prescriptions || selectedVisit.prescriptions.length === 0) && (
                      <li className="text-on-surface-variant list-none italic">
                        No prescriptions recorded for this encounter.
                      </li>
                    )}
                  </ul>
                </div>
              </div>
            </div>
          </div>
        )}
      </div>
    </Layout>
  );
};

export default MedicalRecordPage;