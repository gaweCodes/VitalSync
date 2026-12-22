const states = new WeakMap();

function popupOf(input) {
    return input.parentElement?.querySelector('.vs-combobox__popup') ?? null;
}

function scrollActiveIntoView(input) {
    const id = input.getAttribute('aria-activedescendant');

    if (!id) {
        return;
    }

    document.getElementById(id)?.scrollIntoView({ block: 'nearest' });
}

export function attach(input) {
    const onKeyDown = event => {
        if (event.ctrlKey || event.metaKey) {
            return;
        }

        switch (event.key) {
            case 'ArrowDown':
            case 'ArrowUp':
                event.preventDefault();
                break;
            case 'Enter':
                if (input.hasAttribute('aria-activedescendant')) {
                    event.preventDefault();
                }

                break;
            case 'Escape':
                if (popupOf(input)) {
                    event.preventDefault();
                    event.stopPropagation();
                }

                break;
        }
    };

    const observer = new MutationObserver(() => scrollActiveIntoView(input));

    observer.observe(input, { attributes: true, attributeFilter: ['aria-activedescendant'] });
    input.addEventListener('keydown', onKeyDown);

    states.set(input, { onKeyDown, observer });
}

export function detach(input) {
    const state = states.get(input);

    if (!state) {
        return;
    }

    state.observer.disconnect();
    input.removeEventListener('keydown', state.onKeyDown);
    states.delete(input);
}
