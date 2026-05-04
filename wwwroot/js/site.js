let currentPath = "";
let currentSearch = "";

let selectedItems = [];

let clipboardItems = [];
let clipboardMode = "";

const modal = document.getElementById("modal");
const openBtn = document.getElementById("openBtn");
const closeBtn = document.getElementById("closeBtn");

const uploadBtn = document.getElementById("uploadBtn");
const newFolderBtn = document.getElementById("newFolderBtn");
const copyBtn = document.getElementById("copyBtn");
const cutBtn = document.getElementById("cutBtn");
const pasteBtn = document.getElementById("pasteBtn");
const renameBtn = document.getElementById("renameBtn");

const fileInput = document.getElementById("fileInput");

const searchBox = document.getElementById("searchBox");
const searchBtn = document.getElementById("searchBtn");
const clearSearchBtn = document.getElementById("clearSearchBtn");

const breadcrumbs = document.getElementById("breadcrumbs");
const list = document.getElementById("list");
const statsLabel = document.getElementById("stats");
const clipboardStatus = document.getElementById("clipboardStatus");


window.addEventListener("load", init);

function init() {
    loadFromUrl();
    updateButtons();
    updateClipboardStatus();
    updateSearchClearButton();
}

openBtn.addEventListener("click", () => {
    modal.style.display = "block";
    loadFromUrl();
});

closeBtn.addEventListener("click", () => {
    modal.style.display = "none";
});

uploadBtn.addEventListener("click", () => {
    fileInput.click();
});

fileInput.addEventListener("change", async () => {

    const file = fileInput.files[0];
    if (!file) return;

    const formData = new FormData();
    formData.append("file", file);

    const response = await fetch(
        `/api/files/upload?path=${encodeURIComponent(currentPath || "")}`,
        {
            method: "POST",
            body: formData
        }
    );

    const text = await response.text();

    if (!response.ok) {
        alert("Upload failed: " + text);
        return;
    }

    fileInput.value = "";
    loadDirectory();
});

newFolderBtn.addEventListener("click", async () => {

    const response = await fetch(
        `/api/files/create-folder?path=${encodeURIComponent(currentPath || "")}`,
        {
            method: "POST"
        }
    );

    const text = await response.text();

    if (!response.ok) {
        alert("Failed: " + text);
        return;
    }

    loadDirectory();
});

copyBtn.addEventListener("click", () => {

    if (selectedItems.length === 0) {
        clipboardStatus.innerText = "Select items first.";
        return;
    }

    clipboardItems = [...selectedItems];
    clipboardMode = "copy";

    selectedItems = [];

    updateButtons();
    updateClipboardStatus();
});

cutBtn.addEventListener("click", () => {

    if (selectedItems.length === 0) {
        clipboardStatus.innerText = "Select items first.";
        return;
    }

    clipboardItems = [...selectedItems];
    clipboardMode = "cut";

    selectedItems = [];

    updateButtons();
    updateClipboardStatus();
});

pasteBtn.addEventListener("click", async () => {

    if (!clipboardItems || clipboardItems.length === 0) return;

    // 🔍 Normalize paths
    function normalize(path) {
        return (path || "")
            .replace(/\\/g, "/")
            .replace(/\/+$/, "")
            .toLowerCase();
    }

    // 🚫 Check invalid move: self or child folder
    function isInvalidMove(source, target) {
        source = normalize(source);
        target = normalize(target);

        return source === target || target.startsWith(source + "/");
    }

    const targetPath = currentPath || "";

    // 🚫 VALIDATION LOOP (frontend UX protection)
    for (const item of clipboardItems) {

        const sourcePath = item.path;

        if (isInvalidMove(sourcePath, targetPath)) {
            alert("Cannot copy or move a folder into itself or its subdirectory.");
            return;
        }
    }

    // 🚀 CALL BACKEND
    const response = await fetch("/api/files/paste", {
        method: "POST",
        headers: {
            "Content-Type": "application/json"
        },
        body: JSON.stringify({
            targetPath: targetPath,
            items: clipboardItems.map(x => x.path),
            mode: clipboardMode
        })
    });

    if (!response.ok) {
        const msg = await response.text();
        alert("Paste failed: " + msg);
        return;
    }

    // 🧹 CLEAR CLIPBOARD + REFRESH UI
    clipboardItems = [];
    clipboardMode = "";

    updateClipboardStatus();
    updateButtons();

    loadDirectory();
});

renameBtn.addEventListener("click", async () => {

    if (selectedItems.length !== 1)
        return;

    const item = selectedItems[0];

    const newName = prompt("Enter new name:", item.name);

    if (!newName || newName === item.name)
        return;

    const response = await fetch(
        `/api/files/rename?path=${encodeURIComponent(item.path)}&newName=${encodeURIComponent(newName)}`,
        {
            method: "POST"
        }
    );

    const text = await response.text();

    if (!response.ok) {
        alert("Rename failed: " + text);
        return;
    }

    selectedItems = [];
    updateButtons();
    loadDirectory();
});

deleteBtn.addEventListener("click", async () => {

    if (selectedItems.length === 0) return;

    const deletedNames = [];

    for (const item of selectedItems) {
        const response = await fetch(
            `/api/files/delete?path=${encodeURIComponent(item.path)}`,
            { method: "DELETE" }
        );

        if (response.ok) {
            deletedNames.push(item.name);
        } else {
            console.error("Failed to delete:", item.name);
        }
    }

    // 🧹 Reset selection
    selectedItems = [];

    updateButtons();

    // 📢 Update clipboardStatus instead of popup
    if (deletedNames.length === 1) {
        clipboardStatus.innerText = `Deleted: ${deletedNames[0]}`;
    } else if (deletedNames.length > 1) {
        clipboardStatus.innerText = `Deleted ${deletedNames.length} items`;
    } else {
        clipboardStatus.innerText = "No items deleted";
    }

    loadDirectory();
});

searchBtn.addEventListener("click", () => {
    currentSearch = searchBox.value.trim();

    console.log("Searching for:", currentSearch);

    loadDirectory();
});

clearSearchBtn.addEventListener("click", () => {

    currentSearch = "";
    searchBox.value = "";

    updateSearchClearButton();

    loadDirectory();

});

searchBox.addEventListener("keydown", (e) => {

    if (e.key === "Enter") {
        currentSearch = searchBox.value.trim();
        loadDirectory();
    }

});

searchBox.addEventListener("input", () => {
    updateSearchClearButton();
});

function loadFromUrl() {
    const params = new URLSearchParams(window.location.search);

    currentPath = params.get("path") || "";
    currentSearch = params.get("search") || "";

    searchBox.value = currentSearch;

    loadDirectory();
}

function updateUrl() {
    const url = new URL(window.location);

    if (currentPath)
        url.searchParams.set("path", currentPath);
    else
        url.searchParams.delete("path");

    if (currentSearch)
        url.searchParams.set("search", currentSearch);
    else
        url.searchParams.delete("search");

    history.pushState({}, "", url);
}

async function loadDirectory() {
    const response = await fetch(
        `/api/files/browse?path=${encodeURIComponent(currentPath)}&search=${encodeURIComponent(currentSearch)}`
    );

    if (!response.ok) {
        alert("Unable to load directory.");
        return;
    }

    const items = await response.json();

    render(items);
    updateUrl();
    selectedItems = [];
    updateButtons();
}

function render(items) {
    list.innerHTML = "";
    renderBreadcrumbs();

    let folderCount = 0;
    let fileCount = 0;
    let totalSize = 0;

    items.forEach(item => {

        const row = document.createElement("div");
        row.className = "row";

        const checkbox = document.createElement("input");
        checkbox.type = "checkbox";

        checkbox.addEventListener("change", () => {

            if (checkbox.checked) {
                selectedItems.push(item);
                row.classList.add("selected");
            } else {
                selectedItems = selectedItems.filter(x => x.path !== item.path);
                row.classList.remove("selected");
            }

            updateButtons();
        });

        row.appendChild(checkbox);

        const text = document.createElement("span");
        text.style.marginLeft = "10px";

        if (item.isDirectory) {
            folderCount++;
            text.innerHTML = "📁 " + item.name;

            text.addEventListener("click", () => {
                currentPath = item.path;
                selectedItems = [];
                updateButtons();
                loadDirectory();
            });
        }
        else {
            fileCount++;
            totalSize += item.size;

            text.innerHTML =
                "📄 " +
                item.name +
                " (" +
                item.size.toLocaleString() +
                " bytes)";

            text.addEventListener("click", () => {
                window.location.href =
                    `/api/files/download?path=${encodeURIComponent(item.path)}`;
            });
        }

        row.appendChild(text);
        list.appendChild(row);
    });

    statsLabel.innerText =
        `Folders: ${folderCount} | Files: ${fileCount} | Size: ${totalSize.toLocaleString()} bytes`;
}

function renderBreadcrumbs() {

    breadcrumbs.innerHTML = "";

    const home = document.createElement("span");
    home.className = "crumb";
    home.innerText = "Home";

    home.addEventListener("click", () => {
        currentPath = "";
        selectedItems = [];
        updateButtons();
        loadDirectory();
    });

    breadcrumbs.appendChild(home);

    if (!currentPath)
        return;

    const parts = currentPath.split(/[\\/]/);

    let pathSoFar = "";

    parts.forEach((part) => {

        breadcrumbs.appendChild(
            Object.assign(document.createElement("span"), {
                className: "separator",
                innerText: ">"
            })
        );

        // IMPORTANT: capture immutable value per iteration
        pathSoFar = pathSoFar ? `${pathSoFar}/${part}` : part;

        const thisPath = pathSoFar; // 🔥 freeze value

        const crumb = document.createElement("span");
        crumb.className = "crumb";
        crumb.innerText = part;

        crumb.addEventListener("click", () => {
            currentPath = thisPath;   // ✅ uses frozen value
            selectedItems = [];
            updateButtons();
            loadDirectory();
        });

        breadcrumbs.appendChild(crumb);
    });
}

function updateButtons() {
    deleteBtn.disabled = selectedItems.length === 0;
    renameBtn.disabled = selectedItems.length !== 1;
    pasteBtn.disabled = clipboardItems.length === 0;
}

function updateClipboardStatus() {

    if (clipboardItems.length === 0) {
        clipboardStatus.innerText = "";
        return;
    }

    const count = clipboardItems.length;
    const label = count === 1 ? "item" : "items";

    const verb = clipboardMode === "cut"
        ? "ready to move"
        : "ready to copy";

    clipboardStatus.innerText =
        `Clipboard: ${count} ${label} ${verb}`;
}

function updateSearchClearButton() {

    if (searchBox.value.trim().length > 0) {
        clearSearchBtn.style.display = "block";
    } else {
        clearSearchBtn.style.display = "none";
    }

}







