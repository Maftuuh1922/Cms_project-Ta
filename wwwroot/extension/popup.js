document.addEventListener("DOMContentLoaded", () => {
  const statusIndicator = document.getElementById("status-indicator");
  const overallPercent = document.getElementById("overall-percent");
  const overallBar = document.getElementById("overall-bar");
  
  const statTotal = document.getElementById("stat-total");
  const statOk = document.getElementById("stat-ok");
  const statNotOk = document.getElementById("stat-not-ok");
  const statPending = document.getElementById("stat-pending");
  
  const moduleContainer = document.getElementById("module-container");
  
  const toggleSettingsBtn = document.getElementById("toggle-settings");
  const settingsPanel = document.getElementById("settings-panel");
  const serverUrlInput = document.getElementById("server-url");
  const webhookSecretInput = document.getElementById("webhook-secret");
  const saveSettingsBtn = document.getElementById("save-settings");

  // Default config
  let config = {
    serverUrl: "http://localhost:5072",
    secret: "qe-webhook-secret-2025"
  };

  let currentMatchedModule = null;

  // Load settings dari storage
  if (typeof chrome !== "undefined" && chrome.storage && chrome.storage.local) {
    chrome.storage.local.get(["serverUrl", "secret"], (result) => {
      if (result.serverUrl) {
        config.serverUrl = result.serverUrl.replace(/\/$/, ""); // trim trailing slash
        serverUrlInput.value = config.serverUrl;
      }
      if (result.secret) {
        config.secret = result.secret;
        webhookSecretInput.value = config.secret;
      }
      fetchProgress();
    });
  } else {
    // Fallback jika dibuka sebagai halaman biasa di browser luar extension context
    fetchProgress();
  }

  // Toggle Settings Panel
  toggleSettingsBtn.addEventListener("click", () => {
    if (settingsPanel.style.display === "flex") {
      settingsPanel.style.display = "none";
    } else {
      settingsPanel.style.display = "flex";
    }
  });

  // Simpan Settings
  saveSettingsBtn.addEventListener("click", () => {
    const serverUrl = serverUrlInput.value.trim().replace(/\/$/, "");
    const secret = webhookSecretInput.value.trim();

    config.serverUrl = serverUrl;
    config.secret = secret;

    if (typeof chrome !== "undefined" && chrome.storage && chrome.storage.local) {
      chrome.storage.local.set({ serverUrl, secret }, () => {
        settingsPanel.style.display = "none";
        fetchProgress();
      });
    } else {
      settingsPanel.style.display = "none";
      fetchProgress();
    }
  });

  // Quick Action Buttons
  const btnReportBug = document.getElementById("btn-report-bug");
  const btnOpenWeb = document.getElementById("btn-open-web");

  btnReportBug.addEventListener("click", () => {
    let url = `${config.serverUrl}/IssueLog/Create`;
    if (currentMatchedModule && currentMatchedModule.taskId) {
      url += `?taskId=${currentMatchedModule.taskId}`;
    }
    if (typeof chrome !== "undefined" && chrome.tabs && chrome.tabs.create) {
      chrome.tabs.create({ url: url });
    } else {
      window.open(url, "_blank");
    }
  });

  btnOpenWeb.addEventListener("click", () => {
    const url = `${config.serverUrl}/Home/Dashboard`;
    if (typeof chrome !== "undefined" && chrome.tabs && chrome.tabs.create) {
      chrome.tabs.create({ url: url });
    } else {
      window.open(url, "_blank");
    }
  });

  // Helper untuk mengambil ID unik spreadsheet dari URL
  function getSpreadsheetId(url) {
    if (!url) return null;
    const match = url.match(/\/d\/([a-zA-Z0-9-_]+)/);
    return match ? match[1] : null;
  }

  // Fetch data dari API backend InternHub
  async function fetchProgress() {
    try {
      statusIndicator.className = "status-dot";
      
      // Dapatkan URL tab aktif jika berjalan di extension context
      let activeTabUrl = "";
      if (typeof chrome !== "undefined" && chrome.tabs && chrome.tabs.query) {
        try {
          const tabs = await new Promise((resolve) => {
            chrome.tabs.query({ active: true, currentWindow: true }, resolve);
          });
          if (tabs && tabs[0]) {
            activeTabUrl = tabs[0].url || "";
            // Jika tab aktif adalah website localhost kita, sesuaikan serverUrl secara dinamis
            if (activeTabUrl.startsWith("http://localhost:") || activeTabUrl.startsWith("http://127.0.0.1:")) {
              try {
                const origin = new URL(activeTabUrl).origin;
                if (config.serverUrl !== origin) {
                  config.serverUrl = origin;
                  serverUrlInput.value = origin;
                  chrome.storage.local.set({ serverUrl: origin });
                  console.log("Auto-adjusted serverUrl to match active tab:", origin);
                }
              } catch (err) {
                console.error("Gagal memparsing activeTabUrl:", err);
              }
            }
          }
        } catch (e) {
          console.warn("Gagal mengakses tab aktif:", e);
        }
      }
      
      const response = await fetch(`${config.serverUrl}/api/testing-progress?secret=${config.secret}`, {
        method: "GET",
        headers: {
          "Accept": "application/json"
        },
        credentials: "include"
      });

      if (!response.ok) {
        throw new Error(`HTTP error! status: ${response.status}`);
      }

      const resData = await response.json();
      
      updateUI(resData, activeTabUrl);
      
      statusIndicator.classList.add("online");
      statusIndicator.title = "Terhubung dengan Server";
    } catch (error) {
      console.error("Gagal memuat progress:", error);
      statusIndicator.classList.add("offline");
      statusIndicator.title = "Koneksi ke server gagal. Cek alamat server & token di settings.";
      showErrorState(error.message);
    }
  }

  // Update Tampilan UI
  function updateUI(data, activeTabUrl) {
    const summary = data.summary || { totalTestCase: 0, totalOk: 0, totalNotOk: 0, totalBelum: 0, overallProgress: 0 };
    const modules = data.modules || [];

    // User Profile Detection
    const profileCard = document.getElementById("user-profile-card");
    const userNameEl = document.getElementById("user-name");
    const userRoleEl = document.getElementById("user-role-badge");
    const userAvatarEl = document.getElementById("user-avatar");

    if (data.user) {
      userNameEl.textContent = data.user.fullName || data.user.email;
      userRoleEl.textContent = data.user.role;
      userAvatarEl.textContent = (data.user.fullName || "U").substring(0, 1).toUpperCase();
      profileCard.style.display = "flex";
    } else {
      profileCard.style.display = "none";
    }

    // Notifications Rendering
    const notifSection = document.getElementById("notifications-section");
    const notifContainer = document.getElementById("notif-container");
    const notifBadge = document.getElementById("notif-count-badge");

    if (data.notifications && data.notifications.length > 0) {
      notifSection.style.display = "block";
      notifContainer.innerHTML = "";
      
      let unreadCount = 0;
      data.notifications.forEach(n => {
        if (!n.isRead) unreadCount++;

        const item = document.createElement("div");
        item.style.display = "flex";
        item.style.flexDirection = "column";
        item.style.gap = "2px";
        item.style.fontSize = "10px";
        item.style.padding = "6px 8px";
        item.style.borderRadius = "6px";
        item.style.background = n.isRead ? "transparent" : "rgba(244, 63, 94, 0.08)";
        item.style.border = n.isRead ? "1px solid rgba(255, 255, 255, 0.02)" : "1px solid rgba(244, 63, 94, 0.15)";
        item.style.cursor = "pointer";
        item.style.transition = "background 0.2s";

        item.innerHTML = `
          <div style="font-weight: ${n.isRead ? 'normal' : 'bold'}; color: ${n.isRead ? 'var(--text-muted)' : 'var(--text-main)'}; line-height: 1.3;">
            ${n.message}
          </div>
          <div style="font-size: 8px; color: var(--text-muted); text-align: right;">
            ${new Date(n.createdAt).toLocaleDateString()} ${new Date(n.createdAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
          </div>
        `;

        item.addEventListener("click", () => {
          let url = config.serverUrl + (n.link || "/Notifications");
          if (typeof chrome !== "undefined" && chrome.tabs && chrome.tabs.create) {
            chrome.tabs.create({ url: url });
          } else {
            window.open(url, "_blank");
          }
        });

        notifContainer.appendChild(item);
      });

      if (unreadCount > 0) {
        notifBadge.textContent = unreadCount;
        notifBadge.style.display = "inline-block";
      } else {
        notifBadge.style.display = "none";
      }
    } else {
      notifSection.style.display = "none";
    }

    // Deteksi Modul Aktif Terkait Tab saat ini
    const detectedCard = document.getElementById("detected-card");
    const detectedTitle = document.getElementById("detected-title");
    const detectedBadge = document.getElementById("detected-badge");
    
    detectedCard.style.display = "none"; // Sembunyikan default

    currentMatchedModule = null; // reset default
    if (activeTabUrl) {
      const activeSheetId = getSpreadsheetId(activeTabUrl);
      if (activeSheetId) {
        const matchedModule = modules.find(m => getSpreadsheetId(m.sheetUrl) === activeSheetId);
        if (matchedModule) {
          currentMatchedModule = matchedModule;
          detectedTitle.textContent = matchedModule.title;
          detectedBadge.textContent = `${matchedModule.percent}%`;
          detectedBadge.style.backgroundColor = matchedModule.percent === 100 ? 'var(--accent-emerald)' : 'var(--accent-blue)';
          detectedCard.style.display = "flex";
        }
      } else if (activeTabUrl.startsWith(config.serverUrl) || activeTabUrl.includes("localhost:5072") || activeTabUrl.includes("127.0.0.1:5072")) {
        detectedTitle.innerHTML = `<span style="color: var(--accent-emerald); font-weight: bold;">🖥️ Membuka Web InternHub</span>`;
        detectedBadge.textContent = "DASHBOARD";
        detectedBadge.style.backgroundColor = "var(--accent-blue)";
        detectedCard.style.display = "flex";
      }
    }

    // 1. Update overall card (safe-check)
    if (overallPercent) overallPercent.textContent = `${summary.overallProgress}%`;
    if (overallBar) overallBar.style.width = `${summary.overallProgress}%`;

    if (statTotal) statTotal.textContent = summary.totalTestCase;
    if (statOk) statOk.textContent = summary.totalOk;
    if (statNotOk) statNotOk.textContent = summary.totalNotOk;
    if (statPending) statPending.textContent = summary.totalBelum;

    // Render Recent Bugs
    const recentBugsSection = document.getElementById("recent-bugs-section");
    const bugsContainer = document.getElementById("bugs-container");
    const bugsTitle = document.getElementById("bugs-section-title");
    const bugsSubtitle = document.getElementById("bugs-section-subtitle");
    
    if (recentBugsSection && bugsContainer) {
      let userRole = (data.user && data.user.role) ? data.user.role : "";
      let isAdmin = userRole.toLowerCase() === "admin" || userRole.toLowerCase() === "administrator";
      let isPic = userRole.toLowerCase() === "pic";

      if (bugsTitle) {
        if (isAdmin) {
          bugsTitle.textContent = "Semua Laporan Bug Terbaru";
        } else if (isPic) {
          bugsTitle.textContent = "Bug Ditugaskan ke Saya";
        } else {
          bugsTitle.textContent = "Laporan Bug Saya";
        }
      }

      if (bugsSubtitle) {
        if (isAdmin) {
          bugsSubtitle.textContent = `Total: ${data.summary?.totalBugs || 0}`;
        } else {
          bugsSubtitle.textContent = "5 Terakhir";
        }
      }

      if (data.recentBugs && data.recentBugs.length > 0) {
        recentBugsSection.style.display = "block";
        bugsContainer.innerHTML = "";
        
        data.recentBugs.forEach(bug => {
          const item = document.createElement("div");
          item.style.display = "flex";
          item.style.flexDirection = "column";
          item.style.gap = "4px";
          item.style.padding = "8px";
          item.style.borderRadius = "6px";
          item.style.background = "rgba(255, 255, 255, 0.02)";
          item.style.border = "1px solid rgba(255, 255, 255, 0.04)";
          item.style.cursor = "pointer";
          item.style.transition = "background 0.2s, border-color 0.2s";
          
          item.addEventListener("mouseenter", () => {
            item.style.background = "rgba(255, 255, 255, 0.05)";
            item.style.borderColor = "rgba(255, 255, 255, 0.1)";
          });
          item.addEventListener("mouseleave", () => {
            item.style.background = "rgba(255, 255, 255, 0.02)";
            item.style.borderColor = "rgba(255, 255, 255, 0.04)";
          });
          
          // Set status badge style based on status
          let badgeColor = "var(--text-muted)";
          let badgeBg = "rgba(255, 255, 255, 0.08)";
          if (bug.status === "Open") {
            badgeColor = "var(--accent-amber)";
            badgeBg = "rgba(245, 158, 11, 0.15)";
          } else if (bug.status === "InProgress" || bug.status === "ReadyForRetest") {
            badgeColor = "var(--accent-blue)";
            badgeBg = "rgba(59, 130, 246, 0.15)";
          } else if (bug.status === "Resolved" || bug.status === "Closed") {
            badgeColor = "var(--accent-emerald)";
            badgeBg = "rgba(16, 185, 129, 0.15)";
          }
          
          let reporterSuffix = "";
          if (bug.reporterName) {
            reporterSuffix = bug.reporterName === "Saya" ? " (Saya)" : ` | Oleh: ${bug.reporterName}`;
          }
          
          item.innerHTML = `
            <div style="display: flex; justify-content: space-between; align-items: flex-start; gap: 8px;">
              <span style="font-size: 11px; font-weight: 600; color: #fff; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; flex: 1;">
                ${bug.title}
              </span>
              <span style="font-size: 8px; font-weight: 700; text-transform: uppercase; color: ${badgeColor}; background: ${badgeBg}; padding: 1px 5px; border-radius: 4px; flex-shrink: 0;">
                ${bug.status}
              </span>
            </div>
            <div style="display: flex; justify-content: space-between; align-items: center; font-size: 9px; color: var(--text-muted);">
              <span style="overflow: hidden; text-overflow: ellipsis; white-space: nowrap; max-width: 170px;">
                Menu: ${bug.menuName || "-"}${reporterSuffix}
              </span>
              <span>${new Date(bug.createdAt).toLocaleDateString()}</span>
            </div>
          `;
          
          item.addEventListener("click", () => {
            const url = `${config.serverUrl}/IssueLog/Detail/${bug.id}`;
            if (typeof chrome !== "undefined" && chrome.tabs && chrome.tabs.create) {
              chrome.tabs.create({ url: url });
            } else {
              window.open(url, "_blank");
            }
          });
          
          bugsContainer.appendChild(item);
        });
      } else {
        recentBugsSection.style.display = "block";
        let noBugsMsg = "Belum ada bug yang dilaporkan";
        if (isAdmin) noBugsMsg = "Belum ada temuan bug di sistem";
        else if (isPic) noBugsMsg = "Tidak ada bug ditugaskan untuk Anda";

        bugsContainer.innerHTML = `
          <div style="font-size: 10px; color: var(--text-muted); text-align: center; padding: 15px 0;">
            ${noBugsMsg}
          </div>
        `;
      }
    }

    // 2. Render list modul
    if (moduleContainer) {
      moduleContainer.innerHTML = "";

      if (modules.length === 0) {
        moduleContainer.innerHTML = `
          <div class="empty-state">
            <span>Belum ada modul aktif</span>
            <span style="font-size: 10px;">Tambahkan modul/task di web dashboard InternHub</span>
          </div>
        `;
        return;
      }

      modules.forEach((mod) => {
        const item = document.createElement("div");
        item.className = "module-item";

        // Highlight jika ini modul aktif
        const isMatched = activeTabUrl && getSpreadsheetId(activeTabUrl) === getSpreadsheetId(mod.sheetUrl);
        if (isMatched) {
          item.style.border = "1px solid rgba(59, 130, 246, 0.4)";
          item.style.background = "rgba(59, 130, 246, 0.05)";
        }

        const syncDate = mod.lastSync ? new Date(mod.lastSync).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : "-";

        item.innerHTML = `
          <div class="module-header">
            <div class="module-name" title="${mod.title}">${mod.title} ${isMatched ? '🎯' : ''}</div>
            <div class="module-code">${mod.code}</div>
          </div>
          <div class="module-stats">
            <div class="module-badge-grid">
              <span class="badge badge-ok">✓ ${mod.ok}</span>
              <span class="badge badge-not">✗ ${mod.notOk}</span>
              <span class="badge badge-pending">⌛ ${mod.pending}</span>
            </div>
            <div style="font-size: 10px; font-weight: 700; color: ${mod.percent === 100 ? 'var(--accent-emerald)' : 'var(--accent-blue)'}">
              ${mod.percent}%
            </div>
          </div>
          <div class="progress-bar-container" style="height: 4px;">
            <div class="progress-bar-fill" style="width: ${mod.percent}%; background: ${mod.percent === 100 ? 'var(--accent-emerald)' : 'var(--accent-blue)'}"></div>
          </div>
          <div style="font-size: 8px; color: var(--text-muted); text-align: right; margin-top: 2px;">
            Sync Terakhir: ${syncDate}
          </div>
        `;
        moduleContainer.appendChild(item);
      });
    }
  }

  // Tampilkan State Error jika Server Offline
  function showErrorState(errMsg) {
    if (overallPercent) overallPercent.textContent = "Offline";
    if (overallBar) overallBar.style.width = "0%";
    
    const recentBugsSection = document.getElementById("recent-bugs-section");
    const bugsContainer = document.getElementById("bugs-container");
    
    if (recentBugsSection) recentBugsSection.style.display = "block";
    
    if (bugsContainer) {
      bugsContainer.innerHTML = `
        <div class="empty-state">
          <span style="color: var(--accent-rose); font-weight: bold;">Koneksi Gagal</span>
          <span style="font-size: 10.5px; line-height: 1.4; margin: 4px 0;">Tidak dapat terhubung ke:<br><strong style="color: #fff; word-break: break-all;">${config.serverUrl}</strong>.<br>Pastikan port server benar (misal: :5072).</span>
          <button id="retry-btn" style="background: rgba(255,255,255,0.06); border: 1px solid var(--border-color); color: #fff; padding: 6px 12px; border-radius: 6px; font-size: 10px; cursor: pointer; margin-top: 8px; font-weight: bold;">Coba Hubungkan Ulang</button>
        </div>
      `;

      document.getElementById("retry-btn")?.addEventListener("click", () => {
        fetchProgress();
      });
    }
  }
});
