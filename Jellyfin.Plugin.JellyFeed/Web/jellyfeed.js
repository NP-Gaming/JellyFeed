'use strict';

(function () {
    if (window.__JellyFeedInitialized) {
        return;
    }
    window.__JellyFeedInitialized = true;

    var ROUTE_HASH = '#/jellyfeed';
    var STORAGE_HIDE_WATCHED_KEY = 'jellyfeed.hideWatched';
    var SIDEBAR_ITEM_ATTR = 'data-jellyfeed-nav';

    var state = {
        label: 'JellyFeed',
        enabled: true,
        configLoaded: false,
        filterUserId: '',
        filterMediaType: 'all',
        hideWatched: readStoredBool(STORAGE_HIDE_WATCHED_KEY, false),
        lastNonFeedTitle: document.title || 'Jellyfin',
        loading: false,
        requestCounter: 0
    };

    function readStoredBool(key, fallback) {
        try {
            var val = window.localStorage.getItem(key);
            if (val === 'true') {
                return true;
            }
            if (val === 'false') {
                return false;
            }
        } catch (_err) {
            // Ignore storage restrictions.
        }
        return fallback;
    }

    function writeStoredBool(key, value) {
        try {
            window.localStorage.setItem(key, value ? 'true' : 'false');
        } catch (_err) {
            // Ignore storage restrictions.
        }
    }

    function pick(obj, pascal, camel) {
        if (!obj) {
            return undefined;
        }
        return obj[pascal] !== undefined ? obj[pascal] : obj[camel];
    }

    function getApiClient() {
        return window.ApiClient || null;
    }

    function isAuthenticated() {
        var api = getApiClient();
        return Boolean(api && typeof api.accessToken === 'function' && api.accessToken());
    }

    function authFetchJson(endpoint, queryParams) {
        var api = getApiClient();
        if (!api) {
            return Promise.reject(new Error('Jellyfin ApiClient is not ready.'));
        }

        var url = api.getUrl(endpoint, queryParams || undefined);
        var token = api.accessToken();

        return fetch(url, {
            method: 'GET',
            headers: {
                'Accept': 'application/json',
                'Authorization': 'MediaBrowser Token="' + token + '"'
            }
        }).then(function (response) {
            if (!response.ok) {
                throw new Error('Request failed with HTTP ' + response.status);
            }
            return response.json();
        });
    }

    function isFeedRoute() {
        var hash = (window.location.hash || '').split('?')[0].toLowerCase();
        return hash === ROUTE_HASH || hash === '#!/jellyfeed';
    }

    function loadClientConfigIfNeeded() {
        if (state.configLoaded || !isAuthenticated()) {
            return Promise.resolve();
        }

        state.configLoaded = true;
        return authFetchJson('JellyFeed/Client/Config').then(function (cfg) {
            state.enabled = Boolean(pick(cfg, 'EnableSidebarInjection', 'enableSidebarInjection'));
            state.label = pick(cfg, 'SidebarLabel', 'sidebarLabel') || 'JellyFeed';
            syncSidebarLinks();
            if (isFeedRoute()) {
                document.title = state.label + ' - Jellyfin';
                var titleEl = document.getElementById('jellyfeed-page-title');
                if (titleEl) {
                    titleEl.textContent = state.label;
                }
            }
        }).catch(function () {
            state.configLoaded = false;
        });
    }

    function closeMobileDrawers() {
        var muiBackdrop = document.querySelector('.MuiDrawer-modal .MuiBackdrop-root');
        if (muiBackdrop) {
            muiBackdrop.click();
        }
        var classicBackdrop = document.querySelector('.mainDrawerBackdrop.visible, .mainDrawer-open .mainDrawerBackdrop');
        if (classicBackdrop) {
            classicBackdrop.click();
        }
    }

    function createFeedSvgIcon() {
        var svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
        svg.setAttribute('viewBox', '0 0 24 24');
        svg.setAttribute('width', '22');
        svg.setAttribute('height', '22');
        svg.setAttribute('aria-hidden', 'true');
        svg.setAttribute('fill', 'currentColor');
        svg.style.display = 'block';

        var path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
        // Material "dynamic_feed" inspired icon path
        path.setAttribute(
            'd',
            'M8 8H6v7c0 1.1.9 2 2 2h9v-2H8V8zm12-5h-8c-1.1 0-2 .9-2 2v6c0 1.1.9 2 2 2h8c1.1 0 2-.9 2-2V5c0-1.1-.9-2-2-2zm0 8h-8V7h8v4zM4 12H2v7c0 1.1.9 2 2 2h9v-2H4v-7z'
        );
        svg.appendChild(path);
        return svg;
    }

    function injectIntoModernDrawer() {
        var favLinks = document.querySelectorAll('a[href="#/home?tab=1"], a[href="/home?tab=1"]');
        favLinks.forEach(function (favLink) {
            var listItem = favLink.closest('li');
            var list = listItem ? listItem.parentElement : null;
            if (!list) {
                return;
            }

            var existing = list.querySelector('li[' + SIDEBAR_ITEM_ATTR + '="modern"]');
            if (!state.enabled) {
                if (existing) {
                    existing.remove();
                }
                return;
            }

            if (existing) {
                var labelSpan = existing.querySelector('.jellyfeed-nav-label');
                if (labelSpan && labelSpan.textContent !== state.label) {
                    labelSpan.textContent = state.label;
                }
                var existingAnchor = existing.querySelector('a');
                if (existingAnchor) {
                    existingAnchor.classList.toggle('Mui-selected', isFeedRoute());
                }
                return;
            }

            var li = document.createElement('li');
            li.className = listItem.className || 'MuiListItem-root MuiListItem-gutters';
            li.setAttribute(SIDEBAR_ITEM_ATTR, 'modern');

            var anchor = document.createElement('a');
            anchor.className = favLink.className
                .replace(/\bMui-selected\b/g, '')
                .trim();
            if (isFeedRoute()) {
                anchor.classList.add('Mui-selected');
            }
            anchor.setAttribute('href', ROUTE_HASH);
            anchor.addEventListener('click', function () {
                closeMobileDrawers();
            });

            var iconWrapper = document.createElement('div');
            var refIcon = favLink.querySelector('.MuiListItemIcon-root');
            iconWrapper.className = refIcon ? refIcon.className : 'MuiListItemIcon-root';
            iconWrapper.appendChild(createFeedSvgIcon());

            var textWrapper = document.createElement('div');
            var refText = favLink.querySelector('.MuiListItemText-root');
            textWrapper.className = refText ? refText.className : 'MuiListItemText-root';

            var primaryText = document.createElement('span');
            var refPrimary = favLink.querySelector('.MuiListItemText-primary');
            primaryText.className = (refPrimary ? refPrimary.className : 'MuiTypography-root MuiTypography-body1 MuiListItemText-primary') + ' jellyfeed-nav-label';
            primaryText.textContent = state.label;

            textWrapper.appendChild(primaryText);
            anchor.appendChild(iconWrapper);
            anchor.appendChild(textWrapper);
            li.appendChild(anchor);

            listItem.insertAdjacentElement('afterend', li);
        });
    }

    function injectIntoClassicDrawer() {
        var containers = document.querySelectorAll('.mainDrawer-scrollContainer');
        containers.forEach(function (container) {
            var existing = container.querySelector('a[' + SIDEBAR_ITEM_ATTR + '="classic"]');
            if (!state.enabled) {
                if (existing) {
                    existing.remove();
                }
                return;
            }

            if (existing) {
                var labelSpan = existing.querySelector('.navMenuOptionText');
                if (labelSpan && labelSpan.textContent !== state.label) {
                    labelSpan.textContent = state.label;
                }
                existing.classList.toggle('navMenuOption-selected', isFeedRoute());
                return;
            }

            var anchorTarget = container.querySelector('.navMenuOption[href*="home"]') || container.querySelector('.navMenuOption');
            if (!anchorTarget) {
                return;
            }

            var link = document.createElement('a');
            link.setAttribute('is', 'emby-linkbutton');
            link.setAttribute(SIDEBAR_ITEM_ATTR, 'classic');
            link.className = 'navMenuOption emby-button' + (isFeedRoute() ? ' navMenuOption-selected' : '');
            link.setAttribute('href', ROUTE_HASH);
            link.addEventListener('click', function () {
                closeMobileDrawers();
            });

            var icon = document.createElement('span');
            icon.className = 'material-icons navMenuOptionIcon dynamic_feed';
            icon.setAttribute('aria-hidden', 'true');

            var text = document.createElement('span');
            text.className = 'navMenuOptionText';
            text.textContent = state.label;

            link.appendChild(icon);
            link.appendChild(text);

            anchorTarget.insertAdjacentElement('afterend', link);
        });
    }

    function syncSidebarLinks() {
        injectIntoModernDrawer();
        injectIntoClassicDrawer();
    }

    function updateViewportInsets() {
        var root = document.getElementById('jellyfeed-root');
        if (!root) {
            return;
        }

        var topOffset = 0;
        var leftOffset = 0;

        var headers = document.querySelectorAll('header.MuiAppBar-root, .skinHeader');
        headers.forEach(function (el) {
            var style = window.getComputedStyle(el);
            if (style.display !== 'none' && style.visibility !== 'hidden') {
                var rect = el.getBoundingClientRect();
                if (rect.height > 0 && rect.top <= 4 && rect.bottom > topOffset) {
                    topOffset = Math.round(rect.bottom);
                }
            }
        });

        var dockedDrawer = document.querySelector('.MuiDrawer-docked .MuiDrawer-paper');
        if (dockedDrawer) {
            var drawerStyle = window.getComputedStyle(dockedDrawer);
            if (drawerStyle.display !== 'none' && drawerStyle.visibility !== 'hidden') {
                var drawerRect = dockedDrawer.getBoundingClientRect();
                if (drawerRect.width > 0 && drawerRect.left <= 4 && drawerRect.right < window.innerWidth * 0.6) {
                    leftOffset = Math.round(drawerRect.right);
                }
            }
        }

        root.style.top = topOffset + 'px';
        root.style.left = leftOffset + 'px';
    }

    function formatRelativeTime(isoDate) {
        if (!isoDate) {
            return '';
        }

        var date = new Date(isoDate);
        if (isNaN(date.getTime())) {
            return '';
        }

        var diffMs = Math.max(0, Date.now() - date.getTime());
        var diffHours = Math.floor(diffMs / 3600000);
        if (diffHours < 24) {
            return diffHours <= 1 ? '1 hour ago' : diffHours + ' hours ago';
        }

        var diffDays = Math.floor(diffHours / 24);
        if (diffDays === 1) {
            return '1 day ago';
        }
        if (diffDays < 7) {
            return diffDays + ' days ago';
        }

        var diffWeeks = Math.floor(diffDays / 7);
        if (diffWeeks === 1) {
            return '1 week ago';
        }
        return diffWeeks + ' weeks ago';
    }

    function formatMediaTypeLabel(type) {
        switch (type) {
            case 'Movie':
                return 'Movies';
            case 'Series':
                return 'TV Shows';
            case 'MusicVideo':
                return 'Music Videos';
            case 'Video':
                return 'Videos';
            default:
                return type;
        }
    }

    function getUserInitials(name) {
        if (!name) {
            return '?';
        }
        var parts = name.trim().split(/\s+/);
        if (parts.length === 1) {
            return parts[0].substring(0, 2).toUpperCase();
        }
        return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
    }

    function createPosterCard(item, showAttribution) {
        var api = getApiClient();
        var itemId = pick(item, 'ItemId', 'itemId');
        var imageItemId = pick(item, 'PrimaryImageItemId', 'primaryImageItemId') || itemId;
        var imageTag = pick(item, 'PrimaryImageTag', 'primaryImageTag');
        var title = pick(item, 'Title', 'title') || 'Untitled';
        var mediaType = pick(item, 'MediaType', 'mediaType') || 'Video';
        var year = pick(item, 'ProductionYear', 'productionYear');
        var rating = pick(item, 'CommunityRating', 'communityRating');
        var genres = pick(item, 'Genres', 'genres') || [];
        var activityDate = pick(item, 'ActivityDateUtc', 'activityDateUtc');
        var episodeSummary = pick(item, 'EpisodeSummary', 'episodeSummary');
        var watcher = pick(item, 'Watcher', 'watcher');
        var watched = Boolean(pick(item, 'WatchedByCurrentUser', 'watchedByCurrentUser'));

        var card = document.createElement('a');
        card.className = 'jf-card' + (watched ? ' jf-card-watched' : '');
        card.setAttribute('href', '#/details?id=' + encodeURIComponent(itemId));

        var mediaBox = document.createElement('div');
        mediaBox.className = 'jf-card-poster';

        if (api && imageTag) {
            var img = document.createElement('img');
            img.loading = 'lazy';
            img.alt = title;
            img.src = api.getUrl('Items/' + imageItemId + '/Images/Primary', {
                maxHeight: 420,
                quality: 90,
                tag: imageTag
            });
            img.addEventListener('error', function () {
                img.remove();
                var fallback = document.createElement('div');
                fallback.className = 'jf-card-poster-fallback';
                fallback.textContent = title.substring(0, 1).toUpperCase();
                mediaBox.insertBefore(fallback, mediaBox.firstChild);
            });
            mediaBox.appendChild(img);
        } else {
            var fallback = document.createElement('div');
            fallback.className = 'jf-card-poster-fallback';
            fallback.textContent = title.substring(0, 1).toUpperCase();
            mediaBox.appendChild(fallback);
        }

        // Top-left media type / episode badge
        var topBadge = document.createElement('div');
        topBadge.className = 'jf-badge-type';
        topBadge.textContent = episodeSummary ? episodeSummary : (mediaType === 'Series' ? 'TV Show' : mediaType);
        mediaBox.appendChild(topBadge);

        // Top-right Jellyfin-style green played indicator for fully watched items
        if (watched) {
            var watchedBadge = document.createElement('div');
            watchedBadge.className = 'jf-badge-watched';
            watchedBadge.title = 'Watched';
            watchedBadge.setAttribute('aria-label', 'Watched');
            watchedBadge.innerHTML =
                '<svg viewBox="0 0 24 24" width="16" height="16" fill="currentColor" aria-hidden="true">' +
                '<path d="M9 16.2L4.8 12l-1.4 1.4L9 19 21 7l-1.4-1.4L9 16.2z"/></svg>';
            mediaBox.appendChild(watchedBadge);
        }

        // Bottom-left user attribution chip when enabled
        if (showAttribution && watcher) {
            var watcherName = pick(watcher, 'Name', 'name') || 'User';
            var watcherId = pick(watcher, 'Id', 'id');
            var hasAvatar = Boolean(pick(watcher, 'HasPrimaryImage', 'hasPrimaryImage'));

            var chip = document.createElement('div');
            chip.className = 'jf-watcher-chip';

            if (api && hasAvatar && watcherId) {
                var avatar = document.createElement('img');
                avatar.className = 'jf-watcher-avatar';
                avatar.alt = watcherName;
                avatar.loading = 'lazy';
                avatar.src = api.getUrl('Users/' + watcherId + '/Images/Primary', {
                    maxHeight: 64,
                    quality: 90
                });
                avatar.addEventListener('error', function () {
                    avatar.remove();
                });
                chip.appendChild(avatar);
            } else {
                var initials = document.createElement('span');
                initials.className = 'jf-watcher-initials';
                initials.textContent = getUserInitials(watcherName);
                chip.appendChild(initials);
            }

            var nameSpan = document.createElement('span');
            nameSpan.className = 'jf-watcher-name';
            nameSpan.textContent = watcherName;
            chip.appendChild(nameSpan);

            mediaBox.appendChild(chip);
        }

        var body = document.createElement('div');
        body.className = 'jf-card-body';

        var titleEl = document.createElement('div');
        titleEl.className = 'jf-card-title';
        titleEl.textContent = title;
        titleEl.title = title;
        body.appendChild(titleEl);

        var metaParts = [];
        if (year) {
            metaParts.push(String(year));
        }
        if (typeof rating === 'number' && rating > 0) {
            metaParts.push('★ ' + rating.toFixed(1));
        }
        var rel = formatRelativeTime(activityDate);
        if (rel) {
            metaParts.push(rel);
        }

        var metaEl = document.createElement('div');
        metaEl.className = 'jf-card-meta';
        metaEl.textContent = metaParts.join(' • ');
        body.appendChild(metaEl);

        if (genres.length > 0) {
            var genreEl = document.createElement('div');
            genreEl.className = 'jf-card-genres';
            genreEl.textContent = genres.slice(0, 2).join(', ');
            body.appendChild(genreEl);
        }

        card.appendChild(mediaBox);
        card.appendChild(body);
        return card;
    }

    function renderSection(container, section, showAttribution) {
        var title = pick(section, 'Title', 'title') || '';
        var subtitle = pick(section, 'Subtitle', 'subtitle') || '';
        var items = pick(section, 'Items', 'items') || [];

        var sectionEl = document.createElement('section');
        sectionEl.className = 'jf-section';

        var header = document.createElement('div');
        header.className = 'jf-section-header';

        var titleGroup = document.createElement('div');
        titleGroup.className = 'jf-section-title-group';

        var h2 = document.createElement('h2');
        h2.className = 'jf-section-title';
        h2.textContent = title;
        titleGroup.appendChild(h2);

        if (subtitle) {
            var sub = document.createElement('span');
            sub.className = 'jf-section-subtitle';
            sub.textContent = subtitle;
            titleGroup.appendChild(sub);
        }

        var countBadge = document.createElement('span');
        countBadge.className = 'jf-section-count';
        countBadge.textContent = items.length === 1 ? '1 title' : (items.length + ' titles');

        header.appendChild(titleGroup);
        header.appendChild(countBadge);
        sectionEl.appendChild(header);

        if (items.length === 0) {
            var empty = document.createElement('div');
            empty.className = 'jf-empty-section';
            empty.textContent = 'No matching video activity in this time window.';
            sectionEl.appendChild(empty);
        } else {
            var grid = document.createElement('div');
            grid.className = 'jf-grid';
            items.forEach(function (item) {
                grid.appendChild(createPosterCard(item, showAttribution));
            });
            sectionEl.appendChild(grid);
        }

        container.appendChild(sectionEl);
    }

    function renderFilters(filterBar, feedData) {
        filterBar.innerHTML = '';

        var showAttribution = Boolean(pick(feedData, 'ShowUserAttribution', 'showUserAttribution'));
        var users = pick(feedData, 'AvailableUsers', 'availableUsers') || [];
        var types = pick(feedData, 'AvailableMediaTypes', 'availableMediaTypes') || [];

        // User filter (only when admin enabled user attribution)
        if (showAttribution) {
            var userGroup = document.createElement('label');
            userGroup.className = 'jf-filter-group';

            var userLabel = document.createElement('span');
            userLabel.className = 'jf-filter-label';
            userLabel.textContent = 'User';

            var userSelect = document.createElement('select');
            userSelect.className = 'jf-select';
            userSelect.setAttribute('aria-label', 'Filter by user');

            var allUserOpt = document.createElement('option');
            allUserOpt.value = '';
            allUserOpt.textContent = 'All users';
            userSelect.appendChild(allUserOpt);

            users.forEach(function (u) {
                var opt = document.createElement('option');
                opt.value = pick(u, 'Id', 'id');
                opt.textContent = pick(u, 'Name', 'name');
                if (opt.value === state.filterUserId) {
                    opt.selected = true;
                }
                userSelect.appendChild(opt);
            });

            userSelect.addEventListener('change', function () {
                state.filterUserId = userSelect.value;
                refreshFeed();
            });

            userGroup.appendChild(userLabel);
            userGroup.appendChild(userSelect);
            filterBar.appendChild(userGroup);
        }

        // Type filter
        var typeGroup = document.createElement('div');
        typeGroup.className = 'jf-filter-group jf-type-pills';
        typeGroup.setAttribute('role', 'group');
        typeGroup.setAttribute('aria-label', 'Filter by video type');

        var pillOptions = [{ value: 'all', label: 'All Videos' }];
        var knownTypes = types.length > 0 ? types : ['Movie', 'Series'];
        knownTypes.forEach(function (t) {
            pillOptions.push({ value: t, label: formatMediaTypeLabel(t) });
        });

        pillOptions.forEach(function (opt) {
            var btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'jf-pill' + (state.filterMediaType.toLowerCase() === opt.value.toLowerCase() ? ' jf-pill-active' : '');
            btn.textContent = opt.label;
            btn.addEventListener('click', function () {
                state.filterMediaType = opt.value;
                refreshFeed();
            });
            typeGroup.appendChild(btn);
        });
        filterBar.appendChild(typeGroup);

        // Hide fully watched toggle
        var watchedToggle = document.createElement('label');
        watchedToggle.className = 'jf-toggle-label';

        var checkbox = document.createElement('input');
        checkbox.type = 'checkbox';
        checkbox.className = 'jf-toggle-input';
        checkbox.checked = state.hideWatched;
        checkbox.addEventListener('change', function () {
            state.hideWatched = checkbox.checked;
            writeStoredBool(STORAGE_HIDE_WATCHED_KEY, state.hideWatched);
            refreshFeed();
        });

        var toggleText = document.createElement('span');
        toggleText.textContent = 'Hide what I watched';

        watchedToggle.appendChild(checkbox);
        watchedToggle.appendChild(toggleText);
        filterBar.appendChild(watchedToggle);
    }

    function ensureFeedContainer() {
        var existing = document.getElementById('jellyfeed-root');
        if (existing) {
            updateViewportInsets();
            return existing;
        }

        var root = document.createElement('div');
        root.id = 'jellyfeed-root';

        var inner = document.createElement('div');
        inner.className = 'jf-container';

        var header = document.createElement('div');
        header.className = 'jf-header';

        var headingWrap = document.createElement('div');
        var titleEl = document.createElement('h1');
        titleEl.id = 'jellyfeed-page-title';
        titleEl.className = 'jf-title';
        titleEl.textContent = state.label;

        var subtitleEl = document.createElement('p');
        subtitleEl.id = 'jellyfeed-page-subtitle';
        subtitleEl.className = 'jf-subtitle';
        subtitleEl.textContent = 'See what others on your server have been watching to get inspired.';

        headingWrap.appendChild(titleEl);
        headingWrap.appendChild(subtitleEl);

        var refreshBtn = document.createElement('button');
        refreshBtn.type = 'button';
        refreshBtn.className = 'jf-refresh-btn';
        refreshBtn.textContent = 'Refresh';
        refreshBtn.addEventListener('click', function () {
            refreshFeed();
        });

        header.appendChild(headingWrap);
        header.appendChild(refreshBtn);

        var filterBar = document.createElement('div');
        filterBar.id = 'jellyfeed-filters';
        filterBar.className = 'jf-filter-bar';

        var content = document.createElement('div');
        content.id = 'jellyfeed-content';
        content.className = 'jf-content';

        inner.appendChild(header);
        inner.appendChild(filterBar);
        inner.appendChild(content);
        root.appendChild(inner);

        document.body.appendChild(root);
        updateViewportInsets();
        return root;
    }

    function unmountFeedContainer() {
        var existing = document.getElementById('jellyfeed-root');
        if (existing) {
            existing.remove();
        }
        if (state.lastNonFeedTitle && document.title === state.label + ' - Jellyfin') {
            document.title = state.lastNonFeedTitle;
        }
    }

    function refreshFeed() {
        if (!isFeedRoute()) {
            return;
        }

        ensureFeedContainer();
        var content = document.getElementById('jellyfeed-content');
        var filterBar = document.getElementById('jellyfeed-filters');
        var subtitleEl = document.getElementById('jellyfeed-page-subtitle');

        if (!isAuthenticated()) {
            content.innerHTML = '<div class="jf-notice">Please sign in to Jellyfin to view JellyFeed.</div>';
            return;
        }

        var reqId = ++state.requestCounter;
        content.innerHTML = '<div class="jf-loading">Loading activity feed...</div>';

        var params = {
            mediaType: state.filterMediaType || 'all',
            hideWatched: state.hideWatched ? 'true' : 'false'
        };
        if (state.filterUserId) {
            params.userId = state.filterUserId;
        }

        authFetchJson('JellyFeed/Feed', params).then(function (data) {
            if (reqId !== state.requestCounter || !isFeedRoute()) {
                return;
            }

            var minAge = pick(data, 'MinimumAgeHours', 'minimumAgeHours');
            if (subtitleEl && typeof minAge === 'number') {
                var delayText = minAge >= 24 && minAge % 24 === 0
                    ? ((minAge / 24) === 1 ? '1-day' : (minAge / 24) + '-day')
                    : (minAge + '-hour');
                subtitleEl.textContent = minAge > 0
                    ? ('Video activity from your server (' + delayText + ' privacy delay). Green border marks titles you have fully watched.')
                    : 'Video activity from your server. Green border marks titles you have fully watched.';
            }

            renderFilters(filterBar, data);
            content.innerHTML = '';

            var dbAvailable = Boolean(pick(data, 'DatabaseAvailable', 'databaseAvailable'));
            var statusMessage = pick(data, 'StatusMessage', 'statusMessage');
            if (!dbAvailable) {
                var notice = document.createElement('div');
                notice.className = 'jf-notice jf-notice-warning';
                notice.textContent = statusMessage || 'Playback Reporting database is not available yet.';
                content.appendChild(notice);
                return;
            }

            var showAttribution = Boolean(pick(data, 'ShowUserAttribution', 'showUserAttribution'));
            var weekSection = pick(data, 'WeekSection', 'weekSection');
            var monthSection = pick(data, 'MonthSection', 'monthSection');

            renderSection(content, weekSection, showAttribution);
            renderSection(content, monthSection, showAttribution);
        }).catch(function (err) {
            if (reqId !== state.requestCounter || !isFeedRoute()) {
                return;
            }
            content.innerHTML = '';
            var errorBox = document.createElement('div');
            errorBox.className = 'jf-notice jf-notice-warning';
            errorBox.textContent = 'Could not load JellyFeed: ' + (err && err.message ? err.message : 'Unknown error');
            content.appendChild(errorBox);
        });
    }

    function handleRouteChange() {
        syncSidebarLinks();

        if (isFeedRoute()) {
            if (document.title && document.title !== state.label + ' - Jellyfin') {
                state.lastNonFeedTitle = document.title;
            }
            document.title = state.label + ' - Jellyfin';
            loadClientConfigIfNeeded().then(function () {
                refreshFeed();
            });
        } else {
            unmountFeedContainer();
        }
    }

    var mutationScheduled = false;
    function scheduleDomSync() {
        if (mutationScheduled) {
            return;
        }
        mutationScheduled = true;
        window.requestAnimationFrame(function () {
            mutationScheduled = false;
            loadClientConfigIfNeeded();
            syncSidebarLinks();
            if (isFeedRoute()) {
                updateViewportInsets();
            }
        });
    }

    function init() {
        var observer = new MutationObserver(scheduleDomSync);
        observer.observe(document.body || document.documentElement, {
            childList: true,
            subtree: true
        });

        window.addEventListener('hashchange', handleRouteChange);
        window.addEventListener('popstate', handleRouteChange);
        window.addEventListener('resize', updateViewportInsets);

        loadClientConfigIfNeeded();
        handleRouteChange();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();
