import React, { createContext, useContext, useState, useEffect } from "react";
import { authService, setAccessToken } from "../services/api";

const AuthContext = createContext(null);

export const AuthProvider = ({ children }) => {
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);

  // Silent refresh on initial load using httpOnly cookie
  useEffect(() => {
    const initializeAuth = async () => {
      try {
        const res = await authService.refreshToken();
        const { accessToken, user: userData } = res.data;
        setAccessToken(accessToken);
        setUser(userData);
        if (userData?.tenantId) {
          localStorage.setItem("clinicflow_tenantId", userData.tenantId);
        }
      } catch (err) {
        setAccessToken(null);
        setUser(null);
      } finally {
        setLoading(false);
      }
    };

    initializeAuth();
  }, []);

  // POST /api/Auth/login → AuthResponseDto: { accessToken, expiresAt, user: UserDto, refreshToken }
  const login = async (email, password) => {
    const res = await authService.login({ email, password });
    const { accessToken, refreshToken, user: userData } = res.data;
    setAccessToken(accessToken);
    if (refreshToken) {
      localStorage.setItem("clinicflow_refreshToken", refreshToken);
    }
    if (userData?.tenantId) {
      localStorage.setItem("clinicflow_tenantId", userData.tenantId);
    } else {
      localStorage.removeItem("clinicflow_tenantId");
    }
    setUser(userData);
    return userData;
  };

  // POST /api/Auth/register → RegisterCommand
  const register = async (data) => {
    const registerData = {
      name: data.fullName,
      email: data.email,
      password: data.password,
      tenantId: data.tenantId || null
    };
    const res = await authService.register(registerData);
    return res.data;
  };

  // POST /api/Auth/logout → revoke token & clear cookie
  const logout = async () => {
    try {
      await authService.logout();
    } catch (e) {
      console.error("Logout request failed:", e);
    } finally {
      setAccessToken(null);
      setUser(null);
      localStorage.removeItem("clinicflow_refreshToken");
      localStorage.removeItem("clinicflow_tenantId");
    }
  };

  // Helper: check user roles (consistent with backend UserRole enum)
  // Mapping based on UserRole enum: 1=User (Patient), 2=Admin, 3=Receptionist, 4=Doctor, 5=Patient, 6=SuperAdmin
  const isSuperAdmin = user?.role === 6 || user?.role === "6" || user?.role === "SuperAdmin";
  const isAdmin = user?.role === 2 || user?.role === "2" || user?.role === "Admin" || isSuperAdmin;
  const isReceptionist = user?.role === 3 || user?.role === "3" || user?.role === "Receptionist";
  const isDoctor = user?.role === 4 || user?.role === "4" || user?.role === "Doctor";
  const isPatient = user?.role === 1 || user?.role === "1" || user?.role === "User" || user?.role === 5 || user?.role === "5" || user?.role === "Patient";

  return (
    <AuthContext.Provider value={{
      user,
      login,
      register,
      logout,
      loading,
      isAdmin: isAdmin,
      isDoctor: isDoctor,
      isReceptionist: isReceptionist,
      isPatient: isPatient
    }}>
      {children}
    </AuthContext.Provider>
  );
};

export const useAuth = () => {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside AuthProvider");
  return ctx;
};
