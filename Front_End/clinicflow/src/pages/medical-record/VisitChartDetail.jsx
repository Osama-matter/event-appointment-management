import React from "react";
import {
    ArrowLeft, Activity, ClipboardList, Stethoscope,
    Pill, CheckCircle2, Beaker, ImageIcon, FileSearch
} from "lucide-react";
import { getFileUrl } from "../../services/api";
import { isVitalDanger } from "./utils";
import DiagnosisPill from "./DiagnosisPill";

const VisitChartDetail = ({ selectedVisit, onBack }) => (
    <div className="space-y-8 animate-fade-in">
        <div className="bg-surface border border-outline p-8 rounded-[2rem] shadow-sm">
            <button
                onClick={onBack}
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
);

export default VisitChartDetail;
