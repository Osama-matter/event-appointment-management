import React, { createContext, useContext, useState, useEffect } from "react";
import { authService, setAccessToken, getRefreshTokenFallback, setRefreshTokenFallback } from "../services/api";

const AuthContext = createContext(null);

export const AuthProvider = ({ children }) => {
  const [user, setUser] = useState(() => {
    try {
      const saved = localStorage.getItem("clinicflow_user");
      return saved ? JSON.parse(saved) : null;
    } catch {
      return null;
    }
  });
  const [loading, setLoading] = useState(true);

  // Silent refresh on initial load
  useEffect(() => {
    let isMounted = true;
    const initializeAuth = async () => {
      const savedUser = localStorage.getItem("clinicflow_user");
      const savedRefreshToken = getRefreshTokenFallback();

      // If user isn't logged in, skip calling refresh endpoint to avoid unnecessary 401
      if (!savedUser && !savedRefreshToken) {
        if (isMounted) setLoading(false);
        return;
      }

      try {
        const res = await authService.refreshToken();
        if (!isMounted) return;
        const { accessToken, user: userData, refreshToken } = res.data;
        if (accessToken) setAccessToken(accessToken);
        if (refreshToken) setRefreshTokenFallback(refreshToken);
        if (userData) {
          setUser(userData);
          localStorage.setItem("clinicflow_user", JSON.stringify(userData));
          if (userData.tenantId) {
            localStorage.setItem("clinicflow_tenantId", userData.tenantId);
          }
        }
      } catch (err) {
        if (!isMounted) return;
        setAccessToken(null);
        setRefreshTokenFallback(null);
        localStorage.removeItem("clinicflow_user");
        localStorage.removeItem("clinicflow_tenantId");
        setUser(null);
      } finally {
        if (isMounted) {
          setLoading(false);
        }
      }
    };

    initializeAuth();
    return () => {
      isMounted = false;
    };
  }, []);

  // POST /api/Auth/login → AuthResponseDto: { accessToken, expiresAt, user: UserDto, refreshToken }
  const login = async (email, password) => {
    const res = await authService.login({ email, password });
    const { accessToken, user: userData, refreshToken } = res.data;
    if (accessToken) setAccessToken(accessToken);
    if (refreshToken) setRefreshTokenFallback(refreshToken);
    if (userData) {
      setUser(userData);
      localStorage.setItem("clinicflow_user", JSON.stringify(userData));
      if (userData.tenantId) {
        localStorage.setItem("clinicflow_tenantId", userData.tenantId);
      } else {
        localStorage.removeItem("clinicflow_tenantId");
      }
    }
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

  // POST /api/Auth/logout → revoke token & clear storage
  const logout = async () => {
    try {
      await authService.logout();
    } catch (e) {
      console.error("Logout request failed:", e);
    } finally {
      setAccessToken(null);
      setRefreshTokenFallback(null);
      setUser(null);
      localStorage.removeItem("clinicflow_user");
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
