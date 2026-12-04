window.prolinkStorage = {
    get: key => window.localStorage.getItem(key),
    set: (key, value) => window.localStorage.setItem(key, value),
    remove: key => window.localStorage.removeItem(key)
};

document.addEventListener("click", event => {
    const menu = document.querySelector(".account-menu[open]");
    if (menu && !menu.contains(event.target)) {
        menu.open = false;
    }
});
