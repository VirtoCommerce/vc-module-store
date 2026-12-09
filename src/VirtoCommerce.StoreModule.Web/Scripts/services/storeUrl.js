angular.module('virtoCommerce.storeModule')
    // A store URL is data: open or return it only when it is an absolute http(s) URL, so another scheme (javascript:) never runs
    .factory('virtoCommerce.storeModule.storeUrl', ['$window', function ($window) {
        function isWebUrl(url) {
            if (!angular.isString(url)) {
                return false;
            }
            try {
                var protocol = new URL(url).protocol;
                return protocol === 'http:' || protocol === 'https:';
            } catch (e) {
                return false;
            }
        }

        return {
            isWebUrl: isWebUrl,
            openInNewWindow: function (url) {
                if (isWebUrl(url)) {
                    $window.open(url, '_blank', 'noopener');
                }
            }
        };
    }]);
