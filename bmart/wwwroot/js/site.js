const AUTH_TOKEN_KEY = "bmart_token";
const AUTH_USER_KEY = "bmart_user";
const FALLBACK_IMAGE = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='400' height='400' viewBox='0 0 400 400'%3E%3Crect width='400' height='400' fill='%23e5e7eb'/%3E%3Cg fill='%239ca3af'%3E%3Crect x='140' y='135' width='120' height='95' rx='8' fill='none' stroke='%239ca3af' stroke-width='8'/%3E%3Ccircle cx='172' cy='165' r='10'/%3E%3Cpath d='M148 222l36-34 24 22 20-18 24 30z'/%3E%3C/g%3E%3Ctext x='200' y='265' font-family='sans-serif' font-size='16' font-weight='600' fill='%236b7280' text-anchor='middle'%3ENo Image%3C/text%3E%3C/svg%3E";
const DEFAULT_AVATAR = "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 64 64'%3E%3Ccircle cx='32' cy='32' r='32' fill='%231f2937'/%3E%3Ccircle cx='32' cy='24' r='11' fill='%23ffffff'/%3E%3Cpath d='M14 54c2-11 10-16 18-16s16 5 18 16' fill='%23ffffff'/%3E%3C/svg%3E";

// 1. Custom Toast / UI Popup (pengganti window.alert)
function showToast(message, type = "info", duration = 3500) {
    const container = document.getElementById("toast-container");
    if (!container) return;

    const toast = document.createElement("div");
    toast.className = `toast ${type}`;
    toast.innerHTML = `
        <span>${escapeHtml(message)}</span>
        <button type="button" class="toast-close" aria-label="Close">&times;</button>
    `;

    toast.querySelector(".toast-close").addEventListener("click", () => toast.remove());
    container.appendChild(toast);

    if (duration > 0) {
        setTimeout(() => {
            if (toast.parentElement) toast.remove();
        }, duration);
    }
}

// 2. Manajemen Token & Sesi Pengguna
function saveAuthSession(token, user) {
    localStorage.setItem(AUTH_TOKEN_KEY, token);
    localStorage.setItem(AUTH_USER_KEY, JSON.stringify(user));
}

function getAuthToken() {
    return localStorage.getItem(AUTH_TOKEN_KEY);
}

function getCurrentUser() {
    const raw = localStorage.getItem(AUTH_USER_KEY);
    if (!raw) return null;
    try {
        return JSON.parse(raw);
    } catch {
        return null;
    }
}

function logoutUser() {
    localStorage.removeItem(AUTH_TOKEN_KEY);
    localStorage.removeItem(AUTH_USER_KEY);
    window.location.href = "/Login";
}

function requireAuth() {
    if (!getAuthToken()) {
        window.location.href = "/Login";
        return false;
    }
    return true;
}

// 3. Helper Fetch ke Backend API (otomatis menyisipkan JWT Bearer)
async function apiRequest(endpoint, options = {}) {
    const url = `${window.API_BASE_URL}${endpoint}`;
    const token = getAuthToken();

    const headers = {
        "Content-Type": "application/json",
        ...(options.headers || {})
    };

    if (token) {
        headers["Authorization"] = `Bearer ${token}`;
    }

    const controller = new AbortController();
    const timeoutId = setTimeout(() => controller.abort(), options.timeout || 15000);

    try {
        const response = await fetch(url, {
            ...options,
            headers,
            signal: controller.signal
        });
        clearTimeout(timeoutId);

        let data = null;
        const contentType = response.headers.get("content-type");
        if (contentType && contentType.includes("application/json")) {
            data = await response.json();
        }

        if (response.status === 401 && !endpoint.includes("/auth/login")) {
            logoutUser();
            return { ok: false, status: 401, data };
        }

        return { ok: response.ok, status: response.status, data };
    } catch (err) {
        clearTimeout(timeoutId);
        if (err.name === "AbortError") {
            return { ok: false, status: 504, data: { message: "Koneksi terputus saat mengunggah, silakan coba lagi" } };
        }
        return { ok: false, status: 503, data: { message: "Koneksi terputus, silakan coba lagi." } };
    }
}

// 4. Helper Format Mata Uang IDR & Utilitas UI
function formatIDR(amount) {
    const num = Number(amount) || 0;
    return `IDR ${num.toLocaleString("id-ID")}`;
}

function timeAgo(utcDateString) {
    if (!utcDateString) return "";
    const date = new Date(utcDateString.endsWith("Z") ? utcDateString : utcDateString + "Z");
    const seconds = Math.max(0, Math.floor((new Date() - date) / 1000));

    if (seconds < 60) return "Just now";
    const minutes = Math.floor(seconds / 60);
    if (minutes < 60) return `${minutes} min${minutes > 1 ? "s" : ""} ago`;
    const hours = Math.floor(minutes / 60);
    if (hours < 24) return `${hours} hour${hours > 1 ? "s" : ""} ago`;
    const days = Math.floor(hours / 24);
    return `${days} day${days > 1 ? "s" : ""} ago`;
}

function escapeHtml(text) {
    if (text === null || text === undefined) return "";
    return String(text)
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#039;");
}

function setFieldError(inputId, errorId, message) {
    const input = document.getElementById(inputId);
    const error = document.getElementById(errorId);
    if (input) input.classList.add("is-invalid");
    if (error) {
        error.textContent = message;
        error.classList.add("visible");
    }
}

function clearFieldError(inputId, errorId) {
    const input = document.getElementById(inputId);
    const error = document.getElementById(errorId);
    if (input) input.classList.remove("is-invalid");
    if (error) {
        error.textContent = "";
        error.classList.remove("visible");
    }
}

// 5. Navbar Terautentikasi (Bell Notifikasi + Profile Dropdown & Logout)
let navbarInitialized = false;

async function initAuthenticatedNavbar() {
    const navActions = document.getElementById("nav-actions");
    if (!navActions || !getAuthToken() || navbarInitialized) return;
    navbarInitialized = true;

    const user = getCurrentUser();
    const avatarSrc = user?.profileImage || DEFAULT_AVATAR;

    navActions.innerHTML = `
        <div class="nav-dropdown-wrap" id="notifWrapper">
            <button type="button" class="nav-icon-btn" id="btnNotif" title="Notifications" aria-label="Notifications">
                <svg width="22" height="22" viewBox="0 0 24 24" fill="#f59e0b" stroke="#d97706" stroke-width="1.5">
                    <path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"></path>
                    <path d="M13.73 21a2 2 0 0 1-3.46 0"></path>
                </svg>
                <span class="notif-badge" id="notifBadge" style="display:none;">0</span>
            </button>
            <div class="dropdown-panel notif-panel" id="notifDropdown">
                <div class="notif-panel-header">Notifications</div>
                <div class="notif-panel-body" id="notifList">
                    <div class="notif-empty">Memuat notifikasi...</div>
                </div>
            </div>
        </div>

        <div class="nav-dropdown-wrap" id="profileWrapper">
            <button type="button" class="nav-avatar-btn" id="btnProfile" title="Profile & Logout">
                <img id="navAvatarImg" src="${avatarSrc}" alt="Profile" onerror="this.onerror=null;this.src='${DEFAULT_AVATAR}';" />
            </button>
            <div class="dropdown-panel profile-panel" id="profileDropdown">
                <a href="/EditProfile" class="profile-menu-item">Edit Profile</a>
                <button type="button" id="btnLogout" class="profile-menu-item">Logout</button>
            </div>
        </div>
    `;

    const notifDropdown = document.getElementById("notifDropdown");
    const profileDropdown = document.getElementById("profileDropdown");

    document.getElementById("btnNotif").addEventListener("click", (e) => {
        e.stopPropagation();
        profileDropdown.classList.remove("open");
        notifDropdown.classList.toggle("open");
    });

    document.getElementById("btnProfile").addEventListener("click", (e) => {
        e.stopPropagation();
        notifDropdown.classList.remove("open");
        profileDropdown.classList.toggle("open");
    });

    document.getElementById("btnLogout").addEventListener("click", () => {
        logoutUser();
    });

    document.addEventListener("click", (e) => {
        if (!document.getElementById("notifWrapper")?.contains(e.target)) {
            notifDropdown.classList.remove("open");
        }
        if (!document.getElementById("profileWrapper")?.contains(e.target)) {
            profileDropdown.classList.remove("open");
        }
    });

    await Promise.all([
        syncNavbarUserAvatar(),
        loadNavbarNotifications()
    ]);
}

async function syncNavbarUserAvatar() {
    const res = await apiRequest("/users/me");
    if (!res.ok || !res.data) return;

    const current = getCurrentUser() || {};
    const updated = { ...current, ...res.data };
    localStorage.setItem(AUTH_USER_KEY, JSON.stringify(updated));

    const imgEl = document.getElementById("navAvatarImg");
    if (imgEl && res.data.profileImage) {
        imgEl.src = res.data.profileImage;
    }
}

function updateNotifBadgeCount(count) {
    const badge = document.getElementById("notifBadge");
    if (!badge) return;

    const safeCount = Math.max(0, Number(count) || 0);
    badge.dataset.count = String(safeCount);

    if (safeCount > 0) {
        badge.textContent = safeCount > 99 ? "99+" : String(safeCount);
        badge.style.display = "flex";
    } else {
        badge.textContent = "0";
        badge.style.display = "none";
    }
}

async function loadNavbarNotifications() {
    const list = document.getElementById("notifList");
    const res = await apiRequest("/users/notifications");

    if (!res.ok || !res.data) {
        if (list) {
            list.innerHTML = `<div class="notif-empty">Gagal memuat notifikasi (${res.status}).</div>`;
        }
        return;
    }

    const items = res.data.items || (Array.isArray(res.data) ? res.data : []);
    const unreadCount = res.data.unreadCount ?? items.filter(n => !n.isRead).length;

    updateNotifBadgeCount(unreadCount);

    if (!list) return;

    if (items.length === 0) {
        list.innerHTML = `<div class="notif-empty">Belum ada notifikasi.</div>`;
        return;
    }

    list.innerHTML = items.map(n => {
        const senderName = n.actorName || n.senderUsername || n.actorUsername || "Buyer";
        const preview = n.message || "";
        const relativeTime = timeAgo(n.createdAt);
        const thumb = n.productThumbnail || FALLBACK_IMAGE;
        const link = n.productId ? `/ProductDetail?id=${n.productId}` : "#";
        const isRead = Boolean(n.isRead);

        return `
            <a href="${link}"
               class="notif-item ${isRead ? "read" : "unread"}"
               data-notif-id="${n.notificationId}"
               data-is-read="${isRead}">
                <img src="${thumb}" alt="Product" class="notif-thumb" onerror="this.onerror=null;this.src='${FALLBACK_IMAGE}';" />
                <div class="notif-content">
                    <div class="notif-top">
                        <span class="notif-sender">${escapeHtml(senderName)}</span>
                        <div class="notif-meta">
                            <span class="notif-time">${escapeHtml(relativeTime)}</span>
                            ${isRead ? "" : `<span class="notif-unread-dot" title="Belum dibaca"></span>`}
                        </div>
                    </div>
                    <div class="notif-msg">${escapeHtml(preview)}</div>
                </div>
            </a>
        `;
    }).join("");

    list.querySelectorAll(".notif-item").forEach(itemEl => {
        itemEl.addEventListener("click", async (e) => {
            e.preventDefault();

            const targetUrl = itemEl.getAttribute("href");
            const notifId = itemEl.getAttribute("data-notif-id");
            const isRead = itemEl.getAttribute("data-is-read") === "true";

            if (!isRead && notifId) {
                // 1. Optimistic UI update: decrement badge & ubah tampilan jadi sudah dibaca
                itemEl.setAttribute("data-is-read", "true");
                itemEl.classList.remove("unread");
                itemEl.classList.add("read");
                itemEl.querySelector(".notif-unread-dot")?.remove();

                const badge = document.getElementById("notifBadge");
                const currentCount = parseInt(badge?.dataset.count || "0", 10);
                updateNotifBadgeCount(currentCount - 1);

                // 2. Simpan status IsRead = true ke database sebelum pindah halaman
                await apiRequest(`/users/notifications/${encodeURIComponent(notifId)}/read`, {
                    method: "PATCH"
                });
            }

            if (targetUrl && targetUrl !== "#") {
                window.location.href = targetUrl;
            }
        });
    });
}

// Sinkronkan ulang status notifikasi jika user kembali ke halaman lewat tombol Back browser
window.addEventListener("pageshow", (e) => {
    if (e.persisted && getAuthToken()) {
        loadNavbarNotifications();
    }
});

// Otomatis aktifkan header terautentikasi di semua halaman selain Login/Register
document.addEventListener("DOMContentLoaded", () => {
    const path = window.location.pathname.toLowerCase();
    const isAuthPage = path.includes("/login") || path.includes("/register");

    if (!isAuthPage && requireAuth()) {
        initAuthenticatedNavbar();
    }
});