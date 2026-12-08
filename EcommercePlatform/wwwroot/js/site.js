// NovaMart India Client Scripts
$(document).ready(function () {
    // Quick add to cart with animated feedback
    $('.btn-add-to-cart-ajax').on('click', function (e) {
        e.preventDefault();
        const btn = $(this);
        const productId = btn.data('product-id');
        const name = btn.data('name');
        const image = btn.data('image');
        const price = btn.data('price');
        const originalText = btn.html();

        btn.prop('disabled', true).html('<span class="spinner-border spinner-border-sm me-1"></span> Adding...');

        $.ajax({
            url: '/Cart/Add',
            type: 'POST',
            data: {
                productId: productId,
                name: name,
                image: image,
                price: price,
                quantity: 1,
                isAjax: true
            },
            success: function (res) {
                btn.html('<i class="bi bi-check-lg text-white"></i> Added!');
                $('#cartBadgeCount').text(res.cartCount).removeClass('d-none');

                setTimeout(function () {
                    btn.prop('disabled', false).html(originalText);
                }, 1400);
            },
            error: function () {
                btn.prop('disabled', false).html(originalText);
                alert('Could not add item to cart. Please try again.');
            }
        });
    });

    // Profile photo upload preview at Sign Up
    $('#photoFileInput').on('change', function (e) {
        const file = e.target.files[0];
        if (file) {
            $('#photoFileName').html('<span class="text-success fw-bold"><i class="bi bi-check2-circle"></i> Selected: ' + file.name + '</span>');
            const reader = new FileReader();
            reader.onload = function (evt) {
                $('#currentAvatarPreview').attr('src', evt.target.result);
                $('.avatar-option').removeClass('selected');
            };
            reader.readAsDataURL(file);
        }
    });

    // Preset avatar selector
    $('.avatar-option').on('click', function () {
        $('.avatar-option').removeClass('selected');
        $(this).addClass('selected');
        const src = $(this).data('avatar');
        $('#currentAvatarPreview').attr('src', src);
        $('#selectedAvatarInput').val(src);
        $('#photoFileInput').val('');
        $('#photoFileName').text('Preset avatar selected (or upload your own photo)');
    });
});
