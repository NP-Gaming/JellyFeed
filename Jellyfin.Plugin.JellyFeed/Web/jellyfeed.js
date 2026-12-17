'use strict';

(function () {
    var STORAGE_HIDE_WATCHED_KEY = 'jellyfeed.hideWatched';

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

    function formatWatcherNames(names) {
        if (names.length === 0) {
            return '';
        }
        if (names.length === 1) {
            return names[0];
        }
        if (names.length === 2) {
            return names[0] + ', ' + names[1];
        }
        return names[0] + ', ' + names[1] + ' +' + (names.length - 2);
    }

    function createPosterCard(item, showAttribution, api, getDetailsHref) {
        var itemId = pick(item, 'ItemId', 'itemId');
        var imageItemId = pick(item, 'PrimaryImageItemId', 'primaryImageItemId') || itemId;
        var imageTag = pick(item, 'PrimaryImageTag', 'primaryImageTag');
        var title = pick(item, 'Title', 'title') || 'Untitled';
        var year = pick(item, 'ProductionYear', 'productionYear');
        var rating = pick(item, 'CommunityRating', 'communityRating');
        var genres = pick(item, 'Genres', 'genres') || [];
        var activityDate = pick(item, 'ActivityDateUtc', 'activityDateUtc');
        var watchers = pick(item, 'Watchers', 'watchers') || [];
        var watched = Boolean(pick(item, 'WatchedByCurrentUser', 'watchedByCurrentUser'));

        var card = document.createElement('a');
        card.className = 'jf-card' + (watched ? ' jf-card-watched' : '');
        card.setAttribute('href', getDetailsHref(itemId));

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

        if (showAttribution && watchers.length > 0) {
            var names = watchers.map(function (w) {
                return pick(w, 'Name', 'name') || 'User';
            });

            var chip = document.createElement('div');
            chip.className = 'jf-watcher-chip';
            chip.title = 'Watched by ' + names.join(', ');

            var avatarStack = document.createElement('div');
            avatarStack.className = 'jf-watcher-avatars';

            var visibleBadgeCount = Math.min(names.length, 2);
            for (var i = 0; i < visibleBadgeCount; i++) {
                var initials = document.createElement('span');
                initials.className = 'jf-watcher-initials';
                initials.textContent = getUserInitials(names[i]);
                avatarStack.appendChild(initials);
            }

            chip.appendChild(avatarStack);

            var nameSpan = document.createElement('span');
            nameSpan.className = 'jf-watcher-name';
            nameSpan.textContent = formatWatcherNames(names);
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

    function renderSubsection(parentEl, label, items, showAttribution, api, getDetailsHref) {
        var subEl = document.createElement('div');
        subEl.className = 'jf-subsection';

        var subHeader = document.createElement('div');
        subHeader.className = 'jf-subsection-header';

        var h3 = document.createElement('h3');
        h3.className = 'jf-subsection-title';
        h3.textContent = label;

        var count = document.createElement('span');
        count.className = 'jf-subsection-count';
        count.textContent = String(items.length);

        subHeader.appendChild(h3);
        subHeader.appendChild(count);
        subEl.appendChild(subHeader);

        var grid = document.createElement('div');
        grid.className = 'jf-grid';
        items.forEach(function (item) {
            grid.appendChild(createPosterCard(item, showAttribution, api, getDetailsHref));
        });
        subEl.appendChild(grid);

        parentEl.appendChild(subEl);
    }

    function renderSection(container, section, showAttribution, api, getDetailsHref) {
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
            var movies = [];
            var shows = [];
            var others = [];

            items.forEach(function (item) {
                var mediaType = pick(item, 'MediaType', 'mediaType') || 'Video';
                if (mediaType === 'Movie') {
                    movies.push(item);
                } else if (mediaType === 'Series') {
                    shows.push(item);
                } else {
                    others.push(item);
                }
            });

            if (movies.length > 0) {
                renderSubsection(sectionEl, 'Movies', movies, showAttribution, api, getDetailsHref);
            }
            if (shows.length > 0) {
                renderSubsection(sectionEl, 'TV Shows', shows, showAttribution, api, getDetailsHref);
            }
            if (others.length > 0) {
                renderSubsection(sectionEl, 'Other Videos', others, showAttribution, api, getDetailsHref);
            }
        }

        container.appendChild(sectionEl);
    }

    function mount(root, options) {
        if (!root || root.getAttribute('data-jf-mounted') === 'true') {
            return;
        }
        root.setAttribute('data-jf-mounted', 'true');

        var opts = options || {};
        var api = opts.apiClient || window.ApiClient || null;
        var getDetailsHref = typeof opts.getDetailsHref === 'function'
            ? opts.getDetailsHref
            : function (itemId) {
                return '#/details?id=' + encodeURIComponent(itemId);
            };
        var onUnauthorized = typeof opts.onUnauthorized === 'function' ? opts.onUnauthorized : null;

        function isAuthenticated() {
            return Boolean(api && typeof api.accessToken === 'function' && api.accessToken());
        }

        function authFetchJson(endpoint, queryParams) {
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
                if (response.status === 401) {
                    var authErr = new Error('Unauthorized');
                    authErr.status = 401;
                    throw authErr;
                }
                if (!response.ok) {
                    throw new Error('Request failed with HTTP ' + response.status);
                }
                return response.json();
            });
        }

        var titleEl = root.querySelector('.jf-title');
        var subtitleEl = root.querySelector('.jf-subtitle');
        var refreshBtn = root.querySelector('.jf-refresh-btn');
        var filterBar = root.querySelector('.jf-filter-bar');
        var content = root.querySelector('.jf-content');

        var pageState = {
            filterMediaType: 'all',
            hideWatched: readStoredBool(STORAGE_HIDE_WATCHED_KEY, false),
            requestCounter: 0
        };

        function renderFilters(feedData) {
            filterBar.innerHTML = '';

            var types = pick(feedData, 'AvailableMediaTypes', 'availableMediaTypes') || [];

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
                btn.className = 'jf-pill' + (pageState.filterMediaType.toLowerCase() === opt.value.toLowerCase() ? ' jf-pill-active' : '');
                btn.textContent = opt.label;
                btn.addEventListener('click', function () {
                    pageState.filterMediaType = opt.value;
                    refreshFeed();
                });
                typeGroup.appendChild(btn);
            });
            filterBar.appendChild(typeGroup);

            var watchedToggle = document.createElement('label');
            watchedToggle.className = 'jf-toggle-label';

            var checkbox = document.createElement('input');
            checkbox.type = 'checkbox';
            checkbox.className = 'jf-toggle-input';
            checkbox.checked = pageState.hideWatched;
            checkbox.addEventListener('change', function () {
                pageState.hideWatched = checkbox.checked;
                writeStoredBool(STORAGE_HIDE_WATCHED_KEY, pageState.hideWatched);
                refreshFeed();
            });

            var toggleText = document.createElement('span');
            toggleText.textContent = 'Hide what I watched';

            watchedToggle.appendChild(checkbox);
            watchedToggle.appendChild(toggleText);
            filterBar.appendChild(watchedToggle);
        }

        function refreshFeed() {
            if (!document.body.contains(root)) {
                return;
            }

            if (!isAuthenticated()) {
                if (onUnauthorized) {
                    onUnauthorized();
                    return;
                }
                content.innerHTML = '<div class="jf-notice">Please sign in to Jellyfin to view JellyFeed.</div>';
                return;
            }

            var reqId = ++pageState.requestCounter;
            content.innerHTML = '<div class="jf-loading">Loading activity feed...</div>';

            var params = {
                mediaType: pageState.filterMediaType || 'all',
                hideWatched: pageState.hideWatched ? 'true' : 'false'
            };

            authFetchJson('JellyFeed/Feed', params).then(function (data) {
                if (reqId !== pageState.requestCounter || !document.body.contains(root)) {
                    return;
                }

                var minAgeDays = pick(data, 'MinimumAgeDays', 'minimumAgeDays');
                if (subtitleEl && typeof minAgeDays === 'number') {
                    var delayText = minAgeDays === 0
                        ? 'including today'
                        : (minAgeDays === 1 ? 'activity before today' : ('activity at least ' + minAgeDays + ' calendar days old'));
                    subtitleEl.textContent = 'Video ' + delayText + '. Green border marks titles you have fully watched.';
                }

                renderFilters(data);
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

                renderSection(content, weekSection, showAttribution, api, getDetailsHref);
                renderSection(content, monthSection, showAttribution, api, getDetailsHref);
            }).catch(function (err) {
                if (reqId !== pageState.requestCounter || !document.body.contains(root)) {
                    return;
                }
                if (err && err.status === 401 && onUnauthorized) {
                    onUnauthorized();
                    return;
                }
                content.innerHTML = '';
                var errorBox = document.createElement('div');
                errorBox.className = 'jf-notice jf-notice-warning';
                errorBox.textContent = 'Could not load JellyFeed: ' + (err && err.message ? err.message : 'Unknown error');
                content.appendChild(errorBox);
            });
        }

        if (refreshBtn && !refreshBtn.__jfBound) {
            refreshBtn.__jfBound = true;
            refreshBtn.addEventListener('click', refreshFeed);
        }

        if (isAuthenticated()) {
            authFetchJson('JellyFeed/Client/Config').then(function (cfg) {
                var label = pick(cfg, 'SidebarLabel', 'sidebarLabel') || 'JellyFeed';
                if (titleEl) {
                    titleEl.textContent = label;
                }
                document.title = label + ' - Jellyfin';
            }).catch(function () {
                // Keep default title on error.
            });
        }

        refreshFeed();
    }

    window.JellyFeedPage = {
        mount: mount
    };
})();
