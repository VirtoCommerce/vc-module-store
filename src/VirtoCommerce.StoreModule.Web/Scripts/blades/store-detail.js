angular.module('virtoCommerce.storeModule')
    .controller('virtoCommerce.storeModule.storeDetailController', [
        '$scope', '$injector', 'platformWebApp.bladeNavigationService', 'virtoCommerce.storeModule.stores',
        'platformWebApp.settings', 'platformWebApp.settings.helper', 'virtoCommerce.storeModule.storeUrl',
        function ($scope, $injector, bladeNavigationService, stores, settings, settingsHelper, storeUrl) {
            var catalogs = $injector.get('virtoCommerce.storeModule.catalogs');
            var dialogService = $injector.get('platformWebApp.dialogService');
            var currencyUtils = $injector.get('virtoCommerce.coreModule.currency.currencyUtils');
            var metaFormsService = $injector.get('platformWebApp.metaFormsService');
            var blade = $scope.blade;
            blade.updatePermission = 'store:update';
            blade.subtitle = 'stores.blades.store-detail.subtitle';
            blade.catalogId = undefined;

            blade.refresh = function (parentRefresh) {
                blade.isLoading = true;
                stores.get({ id: blade.currentEntityId },
                    (data) => {
                        initializeBlade(data);
                        if (parentRefresh) {
                            blade.parentBlade.refresh();
                        }
                    });
            }

            blade.metaFields = blade.metaFields ? blade.metaFields : metaFormsService.getMetaFields('storeDetails');

            function initializeBlade(data) {
                data.additionalLanguages = _.without(data.languages, data.defaultLanguage);
                data.additionalCurrencies = _.without(data.currencies, data.defaultCurrency);

                blade.currentEntityId = data.id;
                blade.catalogId = data.catalog;
                blade.title = data.name;

                settingsHelper.fixValues(data.settings);

                if (data.shippingMethods) {
                    data.shippingMethods.sort(function (a, b) { return a.priority - b.priority; });
                }

                if (data.paymentMethods) {
                    data.paymentMethods.sort(function (a, b) { return a.priority - b.priority; });
                }

                _.each(data.shippingMethods, function (x) { settingsHelper.fixValues(x.settings); });
                _.each(data.paymentMethods, function (x) { settingsHelper.fixValues(x.settings); });
                _.each(data.taxProviders, function (x) { settingsHelper.fixValues(x.settings); });

                blade.currentEntity = angular.copy(data);
                blade.origEntity = data;
                blade.isLoading = false;

                //sets security scopes for scope bounded ACL
                if (blade.currentEntity.scopes && angular.isArray(blade.currentEntity.scopes)) {
                    blade.scopes = blade.currentEntity.scopes;
                }

                if (blade.childrenBlades) {
                    _.each(blade.childrenBlades, function (x) {
                        if (x.refresh) {
                            x.refresh(blade.currentEntity);
                        }
                    });
                }
            }

            function isDirty() {
                return !angular.equals(blade.currentEntity, blade.origEntity) && blade.hasUpdatePermission();
            }

            function canSave() {
                return isDirty() && $scope.formScope && $scope.formScope.$valid;
            }

            $scope.saveChanges = function () {
                blade.isLoading = true;

                var entityToSave = angular.copy(blade.currentEntity);
                entityToSave.languages = _.union([entityToSave.defaultLanguage], entityToSave.additionalLanguages);
                entityToSave.currencies = _.union([entityToSave.defaultCurrency], entityToSave.additionalCurrencies);

                settingsHelper.toApiFormat(entityToSave.settings);
                _.each(entityToSave.shippingMethods, function (x) { settingsHelper.toApiFormat(x.settings); });
                _.each(entityToSave.paymentMethods, function (x) { settingsHelper.toApiFormat(x.settings); });
                _.each(entityToSave.taxProviders, function (x) { settingsHelper.toApiFormat(x.settings); });

                stores.update({}, entityToSave, data => blade.refresh(true));
            };

            function deleteEntry() {
                var dialog = {
                    id: "confirmDelete",
                    title: "stores.dialogs.store-delete.title",
                    message: "stores.dialogs.store-delete.message",
                    messageValues: { name: blade.currentEntity.name },
                    callback: function (remove) {
                        if (remove) {
                            blade.isLoading = true;

                            stores.remove({ ids: blade.currentEntityId }, function () {
                                $scope.bladeClose();
                                blade.parentBlade.refresh();
                            });
                        }
                    }
                }
                dialogService.showDeleteConfirmationDialog(dialog);
            }

            function reset() {
                angular.copy(blade.origEntity, blade.currentEntity);
                if (blade.childrenBlades) {
                    _.each(blade.childrenBlades, function (x) {
                        if (x.refresh) {
                            x.refresh(blade.currentEntity);
                        }
                    });
                }
            }

            $scope.setForm = function (form) { $scope.formScope = form; };

            blade.onClose = function (closeCallback) {
                bladeNavigationService.showConfirmationIfNeeded(isDirty(), canSave(), blade, $scope.saveChanges, closeCallback, "stores.dialogs.store-save.title", "stores.dialogs.store-save.message");
            };

            blade.headIcon = 'fa fa-archive';
            blade.toolbarCommands = [
                {
                    name: "platform.commands.save",
                    icon: 'fas fa-save',
                    executeMethod: $scope.saveChanges,
                    canExecuteMethod: canSave,
                    permission: blade.updatePermission
                },
                {
                    name: "platform.commands.reset",
                    icon: 'fa fa-undo',
                    executeMethod: reset,
                    canExecuteMethod: isDirty,
                    permission: blade.updatePermission
                },
                {
                    name: "platform.commands.open-browser", icon: 'fa fa-external-link',
                    executeMethod: function () {
                        storeUrl.openInNewWindow(blade.currentEntity.url);
                    },
                    canExecuteMethod: function () {
                        return blade.currentEntity && storeUrl.isWebUrl(blade.currentEntity.url);
                    }
                },
                {
                    name: "platform.commands.delete", icon: 'fas fa-trash-alt',
                    executeMethod: deleteEntry,
                    canExecuteMethod: function () { return true; },
                    permission: 'store:delete'
                }
            ];

            $scope.openLanguagesDictionarySettingManagement = function () {
                var newBlade = {
                    id: 'settingDetailChild',
                    isApiSave: true,
                    currentEntityId: 'VirtoCommerce.Core.General.Languages',
                    parentRefresh: function (data) { $scope.languages = data; },
                    controller: 'platformWebApp.settingDictionaryController',
                    template: '$(Platform)/Scripts/app/settings/blades/setting-dictionary.tpl.html'
                };
                bladeNavigationService.showBlade(newBlade, blade);
            };

            $scope.openStatesDictionarySettingManagement = function () {
                var newBlade = {
                    id: 'settingDetailChild',
                    isApiSave: true,
                    currentEntityId: 'Stores.States',
                    parentRefresh: function (data) { $scope.storeStates = data; },
                    controller: 'platformWebApp.settingDictionaryController',
                    template: '$(Platform)/Scripts/app/settings/blades/setting-dictionary.tpl.html'
                };
                bladeNavigationService.showBlade(newBlade, blade);
            };

            $scope.$on("refresh-entity-by-id", function (event, id) {
                if (blade.currentEntityId === id) {
                    bladeNavigationService.closeChildrenBlades(blade, blade.refresh);
                }
            });

            blade.refresh();
            $scope.catalogDataSource = (criteria) => catalogs.search(criteria).$promise;
            $scope.storeStates = settings.getValues({ id: 'Stores.States' });
            $scope.languages = settings.getValues({ id: 'VirtoCommerce.Core.General.Languages' });
            $scope.currencyUtils = currencyUtils;
        }]);
