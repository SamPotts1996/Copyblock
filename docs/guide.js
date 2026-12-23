const nav = document.querySelector(".mobile");
const finder = document.getElementById("finder");
const input = document.getElementById("find");
const matches = [...finder.querySelectorAll("#matches a")];
const showSearch = () => {
    nav.open = false;
    finder.showModal();
    input.focus();
    input.select();
};
document.getElementById("search-open").addEventListener("click", showSearch);
document.getElementById("dismiss").addEventListener("click", () => finder.close());
finder.addEventListener("click", event => {
    if (event.target === finder || event.target.closest("a")) finder.close();
});
input.addEventListener("input", () => {
    const terms = input.value.toLowerCase().trim().split(/\s+/);
    for (const link of matches) {
        const text = (link.textContent + " " + link.getAttribute("href")).toLowerCase();
        link.hidden = !terms.every(term => text.includes(term));
    }
    finder.querySelector("p").hidden = matches.some(link => !link.hidden);
    document.getElementById("matches").scrollTop = 0;
});
finder.addEventListener("keydown", event => {
    const links = matches.filter(link => !link.hidden);
    if (event.key === "Enter" && event.target === input) links[0]?.click();
    if ((event.key === "ArrowDown" || event.key === "ArrowUp") && links.length) {
        event.preventDefault();
        const index = links.indexOf(document.activeElement);
        if (event.key === "ArrowUp" && index <= 0) input.focus();
        else links[(index + (event.key === "ArrowDown" ? 1 : -1)) % links.length].focus();
    }
});
document.addEventListener("keydown", event => {
    if (!finder.open && (event.key === "/" || ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k"))
        && !event.target.matches("input,textarea,[contenteditable]")) {
        event.preventDefault();
        showSearch();
    }
    if (event.key === "Escape" && nav.open) {
        nav.open = false;
        nav.querySelector("summary").focus();
    }
});
document.addEventListener("click", event => {
    if (!nav.contains(event.target)) nav.open = false;
});

const choices = [...document.querySelectorAll("[data-prompt]")];
if (choices.length) {
    const hosted = document.body.hasAttribute("data-local-preview");
    const local = location.origin + "/install.md";
    const texts = {
        zip: ["Install Copyblock on this website using INSTALL.md in the attached Copyblock kit.",
            "Attach the kit to your agent, then paste the prompt."],
        local: ["Install Copyblock on this website using the instructions at " + local,
            "For an agent that can reach this computer. For a remote agent, use the ZIP."],
        github: ["Install Copyblock on this website using the instructions at " + document.querySelector("[data-release]").dataset.release,
            "Give this prompt to an agent that can open GitHub and download the release."]
    };
    const choose = name => {
        for (const item of choices) item.setAttribute("aria-pressed", String(item.dataset.prompt === name));
        document.getElementById("instruction").textContent = texts[name][0];
        document.getElementById("prompt-note").textContent = texts[name][1];
        document.getElementById("kit-action").hidden = name !== "zip";
        document.querySelector(".take span").textContent = "Copy prompt";
    };
    for (const item of choices) {
        if (item.dataset.prompt === "local") item.hidden = !hosted;
        item.addEventListener("click", () => choose(item.dataset.prompt));
    }
    choose(hosted ? "local" : location.protocol === "file:" ? "zip" : "github");
}

const recipe = document.getElementById("recipe");
function showFormat() {
    if (!recipe) return;
    const json = location.hash === "#recipe";
    recipe.hidden = !json;
    document.getElementById("human-guide").hidden = json;
    document.querySelector(".toc").hidden = json;
    for (const tab of document.querySelectorAll("[data-reader]")) {
        if (tab.dataset.reader === (json ? "recipe" : "guide")) tab.setAttribute("aria-current","page");
        else tab.removeAttribute("aria-current");
    }
    if (json || location.hash === "#guide") window.scrollTo(0, 0);
    else if (location.hash) document.getElementById(location.hash.slice(1))?.scrollIntoView();
}
showFormat();
window.addEventListener("hashchange", showFormat);

for (const button of document.querySelectorAll(".copy, [data-copy]")) {
    const label = button.querySelector("span");
    const original = label.textContent;
    let timer;
    button.addEventListener("click", async () => {
        const code = button.dataset.copy ? document.getElementById(button.dataset.copy) : button.closest(".snippet").querySelector("code");
        clearTimeout(timer);
        try {
            await navigator.clipboard.writeText(code.textContent.trimEnd());
            label.textContent = "Copied";
        } catch {
            const range = document.createRange();
            range.selectNodeContents(code);
            const selection = window.getSelection();
            selection.removeAllRanges();
            selection.addRange(range);
            label.textContent = "Selected";
        }
        timer = setTimeout(() => { label.textContent = original; }, 1900);
    });
}
const titles = [...document.querySelectorAll("article h2")];
if (titles.length) {
    function highlight() {
        const active = titles.filter(title => title.getBoundingClientRect().top < 150).pop();
        for (const link of document.querySelectorAll(".toc a")) {
            if (active && link.hash === "#" + active.id) link.setAttribute("aria-current", "location");
            else link.removeAttribute("aria-current");
        }
    }
    highlight();
    addEventListener("scroll", highlight, { passive: true });
}

// This preview stays in the browser and never sets a cookie or grants a visit.
const demo = document.querySelector(".demo");
if (demo) {
    const { examples, pages } = JSON.parse(document.getElementById("gallery").content.textContent);
    const target = document.getElementById("target");
    const answers = demo.querySelector(".options");
    const title = demo.querySelector("h2");
    const help = demo.querySelector("p");
    const reset = demo.querySelector(".reset");
    let kind = "Symbols", round = 0;
    function show(retry = false) {
        const question = examples[kind][round];
        document.getElementById("puzzle-setting").textContent = "COPYBLOCK_PUZZLE=" + kind;
        title.innerHTML = "One quick <em>check.</em>";
        help.textContent = (retry ? "One try left. " : "") + question.instruction;
        target.innerHTML = question.targetHtml;
        answers.replaceChildren();
        question.choicesHtml.forEach((icon, index) => {
            const button = document.createElement("button");
            button.type = "button";
            button.setAttribute("aria-label", question.choiceLabels[index]);
            button.innerHTML = icon;
            button.addEventListener("click", () => {
                if (index === question.correct) {
                    title.innerHTML = "You're <em>through.</em>";
                    help.textContent = "On your site the requested page would now open.";
                    button.classList.add("correct");
                } else if (!retry) {
                    round++;
                    show(true);
                    answers.firstElementChild.focus();
                    return;
                } else {
                    title.innerHTML = "Take a <em>break.</em>";
                    help.textContent = "That session would now close. Reset to try the demo again.";
                }
                reset.focus();
                for (const item of answers.children) item.disabled = true;
            });
            answers.append(button);
        });
    }
    reset.addEventListener("click", () => {
        round = round < 2 ? 2 : 0;
        show();
        answers.firstElementChild.focus();
    });
    function selectFrom(key, choose) {
        const controls = document.querySelectorAll("[data-" + key + "]");
        const select = item => {
            for (const option of controls) option.setAttribute("aria-pressed", String(option === item));
            choose(item.dataset[key]);
        };
        for (const control of controls) control.addEventListener("click", () => select(control));
        select(controls[0]);
    }
    selectFrom("examples", value => {
        kind = value;
        round = 0;
        show();
    });
    selectFrom("pages", value => {
        const preview = document.getElementById("preview-page");
        preview.title = value + " decoy preview";
        preview.srcdoc = pages[value];
        document.getElementById("decoy-setting").textContent = "COPYBLOCK_RESPONSE=Decoy   COPYBLOCK_DECOY=" + value;
    });
}
