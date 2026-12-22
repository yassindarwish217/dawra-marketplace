namespace Marketplace;

public static class Assets
{
    public const string Script = """
        // The result message belongs to one action: a refresh or a live reload must not show it again.
        (() => {
          const url = new URL(location.href);
          if (!url.searchParams.has('result')) return;
          url.searchParams.delete('result');
          url.searchParams.delete('about');
          history.replaceState(null, '', url);
        })();
        // Live updates: pages that show orders reload when one of those orders changes,
        // unless the person is typing; then a banner offers the refresh instead.
        (() => {
          const source = document.body.dataset.live;
          if (!source || !window.EventSource) return;
          let seen = null;
          const connect = () => {
            const events = new EventSource(source);
            events.onmessage = changed;
            // The browser stops trying when the server answers with an error or is restarting, so start again.
            events.onerror = () => {
              if (events.readyState !== EventSource.CLOSED) return;
              setTimeout(connect, 5000);
            };
          };
          const changed = (message) => {
            if (seen === null) { seen = message.data; return; }
            if (message.data === seen) return;
            seen = message.data;
            const busy = document.activeElement && document.activeElement.matches('input, textarea, select');
            if (!busy) { location.reload(); return; }
            if (document.querySelector('.live-banner')) return;
            const banner = document.createElement('div');
            banner.className = 'live-banner';
            banner.setAttribute('role', 'status');
            const text = document.createElement('span');
            text.textContent = document.body.dataset.liveText;
            banner.append(text);
            const button = document.createElement('button');
            button.type = 'button';
            button.textContent = document.body.dataset.liveButton;
            button.addEventListener('click', () => location.reload());
            banner.append(button);
            document.body.append(banner);
          };
          connect();
        })();
        document.addEventListener('submit', (event) => {
          const message = event.target.dataset.confirm;
          if (message && !window.confirm(message)) event.preventDefault();
          if (event.defaultPrevented) return;
          const form = event.target;
          if (form.getAttribute('aria-busy') === 'true') {
            event.preventDefault();
            return;
          }
          form.setAttribute('aria-busy', 'true');
          document.querySelector('.progress').hidden = false;
        });
        window.addEventListener('pageshow', () => {
          document.querySelector('.progress').hidden = true;
          document.querySelectorAll('form[aria-busy]').forEach(form => form.removeAttribute('aria-busy'));
        });
        """;

    public const string Style = """
        .qty { display: inline-flex; align-items: center; gap: 6px; margin-inline-end: 8px; }
        .qty form { margin: 0; }
        .qty button { min-width: 36px; min-height: 36px; padding: 0; }
        .qty output { min-width: 2ch; text-align: center; font-weight: 700; }
        .phone-list { list-style: none; padding: 0; display: grid; gap: 8px; }
        .phone-list li { display: flex; gap: 12px; align-items: center; justify-content: space-between; }
        .live-banner { position: fixed; inset-inline: 16px; bottom: 16px; display: flex; gap: 12px; align-items: center; justify-content: space-between;
          padding: 12px 16px; border-radius: 12px; background: #13203a; color: #fff; box-shadow: 0 10px 30px rgba(0,0,0,.25); z-index: 20; }
        :root {
          color-scheme: light;
          font: 16px/1.55 'Avenir Next', Avenir, 'Segoe UI', system-ui, sans-serif;
          color: #102f2e;
          background: #f8faf7;
          --ink: #102f2e;
          --plum: #063e3b;
          --muted: #4c6564;
          --line: #d9e5df;
          --paper: #ffffff;
          --yellow: #ffda66;
          --rose: #e44818;
          --accent: #e4f5ec;
          --radius: 16px;
        }
        * { box-sizing: border-box; }
        body { margin: 0; }
        a { color: inherit; }
        img { display: block; max-width: 100%; }
        [data-role='Customer'] { --accent: #ddf4e9; }
        [data-role='Partner'] { --accent: #e4dbf4; }
        [data-role='Rider'] { --accent: #d8ecd9; }
        [data-role='Admin'] { --accent: #f8dfd9; }
        .header-inner, main { width: min(1248px, calc(100% - 36px)); margin-inline: auto; }
        .site-header { border-bottom: 1px solid var(--line); }
        .header-inner { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 10px 20px; padding-block: 12px; }
        .brand { display: inline-flex; align-items: center; gap: 10px; font-size: 1.7rem; line-height: 1; font-weight: 850; letter-spacing: -.07em; text-decoration: none; }
        .brand-mark { display: inline-grid; place-items: center; width: 39px; height: 39px; border-radius: 50%; background: var(--plum); color: #ffda66; font-family: Georgia, serif; font-size: 1.45rem; line-height: 1; letter-spacing: 0; }
        nav, .actions { display: flex; align-items: center; flex-wrap: wrap; gap: 8px 12px; }
        nav { gap: 4px; }
        nav a, nav button { display: inline-flex; align-items: center; justify-content: center; min-height: 44px; padding-inline: 12px; border-radius: 10px; font-size: .88rem; font-weight: 750; text-decoration: none; }
        nav a:hover, nav a[aria-current='page'] { background: var(--accent); }
        nav form, .actions form { margin: 0; }
        main { min-height: calc(100vh - 150px); padding-block: 22px 54px; }
        h1, h2, h3 { line-height: 1.09; letter-spacing: -.045em; overflow-wrap: anywhere; }
        h1 { margin: 0; font-size: clamp(2rem, 5.4vw, 3.45rem); font-weight: 850; }
        h2 { margin: 0 0 14px; font-size: clamp(1.3rem, 2.8vw, 1.8rem); font-weight: 800; }
        h3 { margin: 0 0 8px; font-size: 1.26rem; font-weight: 800; }
        p { overflow-wrap: anywhere; }
        .eyebrow { margin: 0 0 13px; font-size: .75rem; font-weight: 800; letter-spacing: .11em; text-transform: uppercase; }
        .hero { display: grid; background: #ffdd76; border: 1px solid var(--line); border-radius: 24px; overflow: hidden; }
        .hero-copy { padding: clamp(24px, 3.5vw, 56px); align-self: center; }
        .hero .eyebrow { color: #065651; }
        .hero h1 { font-size: clamp(2.5rem, 5.4vw, 5rem); line-height: 1; font-weight: 900; letter-spacing: -.065em; }
        .hero h1 em { color: #075750; }
        .hero-description { margin: 20px 0 24px; max-width: 39ch; color: #143d3b; font-size: clamp(1rem, 1.6vw, 1.15rem); }
        .hero-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 17px; }
        .hero .button { background: #075750; color: white; gap: 15px; }
        .hero-link { display: inline-flex; min-height: 44px; align-items: center; color: #063e3b; font-weight: 750; text-underline-offset: 4px; }
        .hero-media { position: relative; overflow: hidden; background: #ffdd76; min-height: 215px; }
        .hero-media img { width: 100%; height: 100%; object-fit: cover; object-position: 54% 52%; position: absolute; }
        .section-heading { margin-block-end: 18px; border-bottom: 1px solid var(--line); }
        .section-heading h2 { font-weight: 800; font-size: clamp(1.8rem, 4vw, 2.8rem); }
        .role-section { margin-block-start: clamp(32px, 5.5vw, 62px); scroll-margin-top: 20px; }
        .role-grid, .metric-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 230px), 1fr)); gap: 16px; }
        .role-card, .panel, .metric { border: 1px solid var(--line); border-radius: var(--radius); background: var(--paper); padding: clamp(16px, 2.3vw, 26px); min-width: 0; }
        .role-card { display: flex; flex-direction: column; align-items: flex-start; }
        .role-card.customer { background: #e6f6ed; border-color: #cde8db; }
        .role-card.partner { background: #ffffff; border-color: var(--line); }
        .role-card.rider { background: #ffffff; border-color: var(--line); }
        .role-card.admin { background: #ffffff; border-color: var(--line); }
        .role-card h3 { margin-top: 18px; font-size: 1.48rem; }
        .role-card p { margin: 0 0 17px; color: #435a56; font-size: .94rem; }
        .role-card .actions { margin-top: auto; }
        .role-icon { width: 44px; height: 44px; display: grid; place-items: center; border-radius: 14px; background: var(--paper); }
        .role-icon i { position: relative; display: block; width: 18px; height: 16px; border: 1.8px solid currentColor; border-radius: 4px; }
        .role-icon i::before, .role-icon i::after { content: ''; position: absolute; }
        .customer .role-icon i { margin-top: 6px; }
        .customer .role-icon i::before { inset: -7px 3px auto; height: 7px; border: 1.8px solid currentColor; border-bottom: 0; border-radius: 6px 6px 0 0; }
        .partner .role-icon i::before { inset: 2px -3px auto; border-top: 2px solid currentColor; }
        .partner .role-icon i::after { inset: auto 2px 0 auto; width: 4px; height: 6px; border: 1.5px solid currentColor; border-bottom: 0; }
        .rider .role-icon i { width: 19px; height: 2px; border: 0; background: currentColor; transform: rotate(-24deg); }
        .rider .role-icon i::after { width: 8px; height: 8px; right: 0; top: -3px; border-top: 2px solid; border-right: 2px solid; transform: rotate(45deg); }
        .admin .role-icon i::before { left: 3px; bottom: 3px; width: 2px; height: 4px; background: currentColor; box-shadow: 4px 0 currentColor, 8px -3px currentColor; }
        .page-heading { background: var(--accent); padding: clamp(20px, 4vw, 42px); border-radius: var(--radius); margin: 0 0 22px; }
        .page-heading > p:last-child { margin-bottom: 0; color: #385453; }
        .panel { margin-block: 14px; }
        .role-grid > .panel { margin-block: 0; }
        .panel > form + form { margin-top: 12px; }
        .panel:has(> label), .panel form:has(label), .auth form { display: grid; align-content: start; gap: 13px; }
        .auth { max-width: 650px; margin: 12px auto; }
        .auth .page-heading { background: transparent; padding: 0; }
        .auth .actions { margin-top: 20px; }
        .auth h1 { font-size: clamp(2rem, 5vw, 3.15rem); }
        .auth form > button { justify-self: start; min-width: 124px; }
        label { display: grid; gap: 6px; min-width: 0; font-size: .91rem; font-weight: 720; }
        input, select, button { font: inherit; }
        input:not([type=hidden]), select { width: 100%; min-width: 0; min-height: 46px; padding: 9px 12px; border: 1px solid #a9bdb6; border-radius: 9px; background: #fff; color: var(--ink); }
        button, .button, .text-link { display: inline-flex; align-items: center; justify-content: center; min-height: 44px; padding: 8px 15px; border: 1px solid transparent; border-radius: 9px; background: var(--plum); color: white; font-weight: 750; text-decoration: none; cursor: pointer; }
        button:hover, .button:hover { filter: brightness(1.12); }
        .button.secondary { background: #e5f4ed; color: var(--plum); border-color: #c5e3d6; }
        .text-link { color: var(--plum); background: transparent; padding-inline: 5px; text-decoration: underline; text-underline-offset: 4px; }
        :focus-visible { outline: 3px solid #065651; outline-offset: 3px; }
        .hero :focus-visible { outline-color: #5d2618; }
        .notice { border-radius: 12px; padding: 12px 16px; border: 1px solid; }
        .notice.error { background: #fff0e9; color: #762c16; border-color: #e9bcae; }
        .notice.success { background: #e5f5e7; color: #1c5434; border-color: #bcdcc4; }
        .metric-grid { margin-block-end: 20px; }
        .metric { border-inline-start: 6px solid var(--accent); }
        .metric span, .metric strong { display: block; }
        .metric span, .muted { color: var(--muted); }
        .metric strong { margin-top: 6px; font-size: 1.65rem; overflow-wrap: anywhere; }
        .status { display: inline-flex; margin-block: 4px 8px; padding: 4px 10px; border-radius: 20px; background: var(--accent); color: var(--ink); font-size: .88rem; font-weight: 770; }
        .record { display: flex; justify-content: space-between; flex-wrap: wrap; gap: 14px; align-items: center; padding-block: 12px; border-top: 1px solid var(--line); }
        .record p { margin: 0; color: var(--muted); }
        .table-scroll { overflow: auto; border: 1px solid var(--line); border-radius: 12px; }
        table { width: 100%; border-collapse: collapse; text-align: left; font-variant-numeric: tabular-nums; }
        th, td { padding: 9px 12px; border-bottom: 1px solid var(--line); white-space: nowrap; }
        th { background: var(--accent); font-size: .87rem; }
        tbody tr:nth-child(even) { background: #fbf5f4; }
        tbody tr:last-child td { border-bottom: 0; }
        .skip { position: fixed; top: -80px; left: 12px; padding: 10px; background: white; }
        .skip:focus { top: 10px; z-index: 1; }
        .tracker { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 6px; margin: 10px 0 14px; padding: 0; list-style: none; counter-reset: step; }
        .tracker li { position: relative; padding-top: 30px; font-size: .82rem; font-weight: 720; color: var(--muted); text-align: center; }
        .tracker li::before { counter-increment: step; content: counter(step); position: absolute; top: 0; left: 50%; transform: translateX(-50%); width: 24px; height: 24px; display: grid; place-items: center; border-radius: 50%; background: #efe6e4; color: var(--muted); font-size: .78rem; z-index: 1; }
        .tracker li::after { content: ''; position: absolute; top: 11px; left: -50%; width: 100%; height: 3px; background: #efe6e4; }
        .tracker li:first-child::after { display: none; }
        .tracker li.done, .tracker li.now { color: var(--ink); }
        .tracker li.done::before { content: '✓'; background: #2f7a4b; color: white; }
        .tracker li.done::after, .tracker li.now::after { background: #2f7a4b; }
        .tracker li.now::before { background: var(--yellow); color: var(--ink); box-shadow: 0 0 0 4px #ffce5555; }
        .tracker small { display: block; font-weight: 500; color: var(--muted); }
        .tracker.cancelled li { text-decoration: line-through; opacity: .55; }
        .eta { margin: 0 0 12px; padding: 10px 14px; border-radius: 12px; background: #fff4d6; border: 1px solid #f1dc9c; }
        .eta small { display: block; color: var(--muted); }
        .eta.late { background: #fff0e9; border-color: #e9bcae; }
        .jump { display: flex; flex-wrap: wrap; gap: 8px; margin: 0 0 18px; }
        .jump a { padding: 6px 12px; border-radius: 20px; background: var(--paper); border: 1px solid var(--line); text-decoration: none; font-weight: 700; font-size: .9rem; }
        .jump a:hover { background: var(--accent); }
        section[id] { scroll-margin-top: 16px; }
        .site-header { background: var(--paper); }
        nav .nav-signin { background: var(--plum); color: white; }
        .delivery-location { display: flex; align-items: center; justify-content: space-between; gap: 12px; flex-wrap: wrap; padding: 15px 18px; margin-block-end: 14px; border-radius: 14px; background: #e5f5ed; }
        .delivery-location div { min-width: 0; overflow-wrap: anywhere; }
        .delivery-location strong { margin-inline: 6px; }
        .delivery-location span { color: var(--muted); }
        .catalog-heading { background: transparent; padding: 10px 0 0; margin-bottom: 14px; }
        .catalog-filters { display: grid; gap: 12px; padding: 15px; margin-block-end: 20px; border: 1px solid var(--line); border-radius: var(--radius); background: var(--paper); }
        .filter-more { border-top: 1px solid var(--line); }
        .filter-more summary { min-height: 44px; padding: 10px 0; font-weight: 700; color: #063e3b; cursor: pointer; }
        .filter-options { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 9px; }
        .filter-options .filter-check { display: inline-flex; align-items: center; min-height: 44px; }
        .filter-check input[type=checkbox] { width: 19px; height: 19px; min-height: 0; accent-color: #075750; }
        .store-card { display: flex; flex-direction: column; min-width: 0; padding: 17px; border: 1px solid var(--line); overflow: hidden; border-radius: var(--radius); background: var(--paper); }
        .store-card-top, .store-card-foot { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: 6px 11px; font-size: .86rem; }
        .store-card-top { color: var(--muted); margin-bottom: 16px; }
        .store-card h3 a { text-underline-offset: 4px; }
        .store-card p, .store-card-foot { color: var(--muted); }
        .store-card p { margin: 0 0 12px; }
        .store-card-foot { border-top: 1px solid var(--line); padding-top: 6px; margin-top: auto; }
        .store-status { padding: 3px 8px; border-radius: 20px; color: #6f3922; background: #f5e0d0; font-weight: 750; }
        .store-status.open { color: #214f37; background: #deeddd; }
        .order-tabs { gap: 6px; margin-block-end: 14px; }
        .order-tabs a { border: 1px solid var(--line); background: var(--paper); }
        .order-tabs a[aria-current='page'] { border-color: #075750; color: #063e3b; background: #ffdd76; }
        .order-tabs a span { margin-inline-start: 7px; font-variant-numeric: tabular-nums; }
        .order-list { display: grid; gap: 10px; }
        .order-card { display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; gap: 10px 14px; padding: 15px; background: var(--paper); border: 1px solid var(--line); border-radius: var(--radius); }
        .order-card h2 { font-size: 1.22rem; margin: 0; }
        .order-card p { margin: 0; color: var(--muted); }
        .order-card .status { justify-self: end; }
        @media (min-width: 690px) {
          .catalog-filters { grid-template-columns: minmax(200px, 1.5fr) minmax(150px, 1fr) auto; align-items: end; }
          .catalog-filters .filter-more { grid-column: 1 / -1; grid-row: 2; }
          .catalog-filters .actions { justify-content: end; }
          .filter-options { grid-template-columns: repeat(2, minmax(0, 190px)) auto auto; align-items: end; }
          .order-card { grid-template-columns: minmax(0, 1fr) minmax(115px, auto) minmax(90px, auto) auto; }
          .order-card .status { justify-self: start; }
        }
        @media (min-width: 580px) {
          .auth form:has(input[name='first_name']) { grid-template-columns: repeat(2, minmax(0, 1fr)); }
          .auth form:has(input[name='first_name']) > button { grid-column: 1 / -1; }
          .landing-roles { grid-template-columns: repeat(2, minmax(0, 1fr)); }
        }
        @media (min-width: 820px) {
          main { padding-block-start: 32px; }
          .hero { grid-template-columns: 46% 54%; min-height: 455px; }
          .landing-roles { grid-template-columns: repeat(4, minmax(0, 1fr)); }
        }
        @media (max-width: 579px) {
          .hero { border-radius: 23px; }
          .hero-media { min-height: 0; aspect-ratio: 1.68; }
          .hero-media img { object-position: 50% 43%; }
          .header-inner, main { width: calc(100% - 30px); }
          .header-inner > nav { flex: 1 0 100%; gap: 3px; }
          .header-inner nav a, .header-inner nav button { font-size: .82rem; padding-inline: 8px; }
          .role-section .landing-roles { grid-template-columns: 1fr; }
        }
        """;
}
